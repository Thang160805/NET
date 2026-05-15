using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using TTTA.Areas.Admin.Models.Consultations;
using TTTA.Models;

namespace TTTA.Areas.Admin.Controllers
{

    [Area("Admin")]
    public class ConsultationController:Controller
    {
        private readonly DataContext _context;

        public ConsultationController(DataContext dataContext)
        {
            _context = dataContext;
        }

        public async Task<IActionResult> Index(string? search, string? status, int page = 1, int pageSize = 8)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            if (page < 1) page = 1;
            if (pageSize <= 0) pageSize = 8;

            var query = _context.Consultations
                .AsNoTracking()
                .GroupJoin(
                    _context.Courses.AsNoTracking(),
                    consultation => consultation.CourseId,
                    course => course.Id,
                    (consultation, courses) => new { consultation, courses })
                .SelectMany(
                    item => item.courses.DefaultIfEmpty(),
                    (item, course) => new
                    {
                        Consultation = item.consultation,
                        CourseName = course == null ? "Chưa cập nhật" : course.CourseName,
                        CourseCode = course == null ? "" : course.CourseCode
                    });

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();
                query = query.Where(t =>
                    t.Consultation.FullName.Contains(search) ||
                    t.Consultation.Phone.Contains(search) ||
                    t.CourseName.Contains(search) ||
                    t.CourseCode.Contains(search));
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                status = status.Trim();
                query = query.Where(t => t.Consultation.Status == status);
            }

            var totalItems = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);
            if (totalPages > 0 && page > totalPages)
            {
                page = totalPages;
            }

            var items = await query
                .OrderByDescending(t => t.Consultation.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(t => new ConsultationResponse
                {
                    Id = t.Consultation.Id,
                    FullName = t.Consultation.FullName,
                    Phone = t.Consultation.Phone,
                    CourseId = t.Consultation.CourseId,
                    CourseCode = t.CourseCode,
                    CourseName = t.CourseName,
                    AvailableTime = t.Consultation.AvailableTime,
                    Note = t.Consultation.Note,
                    Status = t.Consultation.Status,
                    AdminNote = t.Consultation.AdminNote,
                    ContactedAt = t.Consultation.ContactedAt,
                    CreatedAt = t.Consultation.CreatedAt,
                    UpdatedAt = t.Consultation.UpdatedAt
                })
                .ToListAsync();

            var summary = await BuildSummaryAsync();

            var model = new ConsultationIndexViewModel
            {
                Items = items,
                Summary = summary,
                Search = search,
                Status = status,
                CurrentPage = page,
                PageSize = pageSize,
                TotalItems = totalItems,
                TotalPages = totalPages
            };

            return View( model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(long id, string status, string? adminNote)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            var consultation = await _context.Consultations.FirstOrDefaultAsync(t => t.Id == id);
            if (consultation == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy liên hệ tư vấn.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index));
            }

            status = string.IsNullOrWhiteSpace(status) ? "New" : status.Trim();
            var validStatuses = new[] { "New", "Contacting", "Contacted", "Closed" };
            if (!validStatuses.Contains(status))
            {
                TempData["ToastMessage"] = "Trạng thái liên hệ không hợp lệ.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index));
            }

            consultation.Status = status;
            consultation.AdminNote = (adminNote ?? "").Trim();
            consultation.UpdatedAt = DateTime.Now;
            if (status == "Contacted" || status == "Closed")
            {
                consultation.ContactedAt ??= DateTime.Now;
            }

            await _context.SaveChangesAsync();

            TempData["ToastMessage"] = "Đã cập nhật liên hệ tư vấn.";
            TempData["ToastType"] = "success";
            return RedirectToAction(nameof(Index));
        }

        private async Task<ConsultationSummaryResponse> BuildSummaryAsync()
        {
            var consultations = await _context.Consultations
                .AsNoTracking()
                .ToListAsync();

            return new ConsultationSummaryResponse
            {
                TotalItems = consultations.Count,
                NewCount = consultations.Count(t => t.Status == "New"),
                ContactingCount = consultations.Count(t => t.Status == "Contacting"),
                ContactedCount = consultations.Count(t => t.Status == "Contacted" || t.Status == "Closed"),
                TodayCount = consultations.Count(t => t.CreatedAt.Date == DateTime.Today)
            };
        }
    }
}


