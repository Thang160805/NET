using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using TTTA.Models;

namespace TTTA.Controllers
{
    public class ConsultationController:Controller
    {
        private const string CourseStatusClosed = "Closed";
        private const string CourseStatusClosedRegistration = "ClosedRegistration";
        private readonly DataContext _context;

        public ConsultationController(DataContext dataContext)
        {
            _context = dataContext;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            await LoadCourseOptionsAsync();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(Consultations consultations)
        {
            await LoadCourseOptionsAsync(consultations.CourseId);

            ViewBag.FullName = consultations.FullName;
            ViewBag.Phone = consultations.Phone;
            ViewBag.AvailableTime = consultations.AvailableTime;
            ViewBag.Note = consultations.Note;

            if (string.IsNullOrWhiteSpace(consultations.FullName) || string.IsNullOrWhiteSpace(consultations.Phone))
            {
                TempData["ConsultationMessage"] = "Vui lòng nhập họ và tên, số điện thoại.";
                TempData["ConsultationType"] = "error";
                return View();
            }

            if (consultations.CourseId <= 0)
            {
                TempData["ConsultationMessage"] = "Vui lòng chọn khóa học quan tâm.";
                TempData["ConsultationType"] = "error";
                return View();
            }

            var today = DateTime.Today;
            var course = await _context.Courses
                .AsNoTracking()
                .FirstOrDefaultAsync(t =>
                    t.Id == consultations.CourseId &&
                    t.CourseName != "" &&
                    t.Status != CourseStatusClosed &&
                    t.Status != CourseStatusClosedRegistration &&
                    (!t.EndDate.HasValue || t.EndDate.Value.Date >= today));

            if (course == null)
            {
                TempData["ConsultationMessage"] = "Khóa học đã chọn không hợp lệ.";
                TempData["ConsultationType"] = "error";
                return View();
            }

            try
            {
                var now = DateTime.Now;
                consultations.FullName = consultations.FullName.Trim();
                consultations.Phone = consultations.Phone.Trim();
                consultations.AvailableTime = (consultations.AvailableTime ?? "").Trim();
                consultations.Note = (consultations.Note ?? "").Trim();
                consultations.Status = "New";
                consultations.AdminNote = "";
                consultations.ContactedAt = null;
                consultations.CreatedAt = now;
                consultations.UpdatedAt = now;

                _context.Consultations.Add(consultations);
                await _context.SaveChangesAsync();

                TempData["ConsultationMessage"] = "Đã nhận thông tin tư vấn. Trung tâm sẽ liên hệ lại trong ngày làm việc.";
                TempData["ConsultationType"] = "success";
                return RedirectToAction(nameof(Index));
            }
            catch
            {
                TempData["ConsultationMessage"] = "Gửi yêu cầu tư vấn thất bại. Vui lòng thử lại.";
                TempData["ConsultationType"] = "error";
                return View();
            }
        }

        private async Task LoadCourseOptionsAsync(long selectedCourseId = 0)
        {
            var today = DateTime.Today;
            var courses = await _context.Courses
                .AsNoTracking()
                .Where(t =>
                    t.CourseName != "" &&
                    t.Status != CourseStatusClosed &&
                    t.Status != CourseStatusClosedRegistration &&
                    (!t.EndDate.HasValue || t.EndDate.Value.Date >= today))
                .OrderBy(t => t.CourseName)
                .ToListAsync();

            ViewBag.Courses = courses;
            ViewBag.SelectedCourseId = selectedCourseId;
        }
    
    }
}
