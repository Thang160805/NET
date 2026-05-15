using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using TTTA.Areas.Admin.Models;
using TTTA.Models;
using Microsoft.EntityFrameworkCore;

namespace TTTA.Areas.Admin.Controllers
{
    [Area("Admin")]
    public class StudentController : Controller
    {
        private const string CourseRegistrationStatusCancelled = "Cancelled";
        private const string EnrollmentStatusActive = "Active";

        private readonly DataContext _context;
        public StudentController(DataContext dataContext)
        {
            _context = dataContext;
        }
        [HttpGet]
        public async Task<IActionResult> Index(string? search, string? subject, int page = 1, int pageSize = 6)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }
            if (page < 1) page = 1;
            if (pageSize <= 0) pageSize = 6;

            var officiallyRegisteredStudentIds = _context.CourseRegistrations
                .AsNoTracking()
                .Where(registration => registration.Status != CourseRegistrationStatusCancelled)
                .Select(registration => registration.StudentId)
                .Distinct();

            var registeredStudentQuery = _context.Students
                .AsNoTracking()
                .Where(s =>
                    s.User.Role == "Student" &&
                    officiallyRegisteredStudentIds.Contains(s.Id))
                .AsQueryable();

            var query = registeredStudentQuery;

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();
                query = query.Where(s =>
                    s.User.FullName.Contains(search) ||
                    s.User.Email.Contains(search) ||
                    s.User.Phone.Contains(search) ||
                    s.Parent.FullName.Contains(search) ||
                    s.Parent.Phone.Contains(search));
            }

            if (!string.IsNullOrWhiteSpace(subject))
            {
                subject = subject.Trim();
                query = query.Where(s => s.Level == subject);
            }

            var subjectOptions = await registeredStudentQuery
                .Where(s => !string.IsNullOrWhiteSpace(s.Level))
                .Select(s => s.Level)
                .Distinct()
                .OrderBy(level => level)
                .ToListAsync();

            var totalItems = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);

            if (totalPages > 0 && page > totalPages)
            {
                page = totalPages;
            }

            var list = await query
                .OrderBy(s => s.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(s => new StudentReponse
                {
                    Id = s.Id,
                    FullName = s.User.FullName,
                    BirdOfDate = s.User.BirthOfDate,
                    Class = s.Level,
                    ParentFullName = s.Parent.FullName,
                    ParentPhone = s.Parent.Phone,
                    Status = s.Status
                })
                .ToListAsync();

            var model = new StudentIndexViewModel
            {
                Items = list,
                SubjectOptions = subjectOptions,
                Search = search,
                Subject = subject,
                CurrentPage = page,
                PageSize = pageSize,
                TotalItems = totalItems,
                TotalPages = totalPages
            };

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(long? id)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }
            if (id == null || id == 0)
            {
                return NotFound();
            }
            var student = await _context.Students.AsNoTracking()
            .Where(s => s.Id == id && s.User.Role == "Student")
            .Select(s => new StudentRequest
            {
                FullName = s.User.FullName,
                Email = s.User.Email,
                BirthOfDate = s.User.BirthOfDate,
                Phone = s.User.Phone,
                Address = s.User.Address,
                ParentFullName = s.Parent.FullName,
                ParentPhone = s.Parent.Phone,
                ParentEmail = s.Parent.Email,
                Relationship = s.Parent.Relationship,
                ParentAddress = s.Parent.Address,
                Level = s.Level,
                Status = s.Status
            }).FirstOrDefaultAsync();
            if (student == null)
            {
                TempData["ToastMessage"] = "Student not found.";
                TempData["ToastType"] = "error";
                return RedirectToAction("Index");
            }
            ViewBag.StudentId = id.Value;
            return View(student);
        }
        [HttpPost]
        [AutoValidateAntiforgeryToken]
        public async Task<IActionResult> Edit(long id, StudentRequest studentRequest)
        {
            var student = await _context.Students.FirstOrDefaultAsync(s => s.Id == id);
            if (student == null)
            {
                TempData["ToastMessage"] = "Student not found.";
                TempData["ToastType"] = "error";
                return RedirectToAction("Index");
            }
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == student.UserId && u.Role == "Student");
            if (user == null)
            {
                TempData["ToastMessage"] = "Student account not found.";
                TempData["ToastType"] = "error";
                return RedirectToAction("Index");

            }
            var parent = await _context.Parents.FirstOrDefaultAsync(p => p.Id == student.ParentId);
            if (parent == null)
            {
                TempData["ToastMessage"] = "Parent not found.";
                TempData["ToastType"] = "error";
                return RedirectToAction("Index");
            }
            var EmailExist = await _context.Users.AnyAsync(u => u.Email == studentRequest.Email && u.Id != id);
            if (EmailExist)
            {
                TempData["ToastMessage"] = "Email already exists";
                TempData["ToastType"] = "error";
                ViewBag.StudentId = id;
                return View(studentRequest);
            }
            var EmailParentExist = await _context.Parents.AnyAsync(p => p.Email == studentRequest.ParentEmail && p.Id != student.ParentId);
            if (EmailParentExist)
            {
                TempData["ToastMessage"] = "Email Parents already exists";
                TempData["ToastType"] = "error";
                ViewBag.StudentId = id;
                return View(studentRequest);
            }
            user.FullName = studentRequest.FullName;
            user.Email = studentRequest.Email;
            user.BirthOfDate = studentRequest.BirthOfDate;
            user.Phone = studentRequest.Phone;
            user.Address = studentRequest.Address;
            user.UpdatedAt = DateTime.Now;
            parent.FullName = studentRequest.ParentFullName;
            parent.Phone = studentRequest.ParentPhone;
            parent.Email = studentRequest.ParentEmail;
            parent.Relationship = studentRequest.Relationship;
            parent.Address = studentRequest.ParentAddress;
            parent.UpdatedAt = DateTime.Now;
            student.Level = studentRequest.Level;
            student.Status = studentRequest.Status;
            student.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();
            TempData["ToastMessage"] = "Student updated successfully.";
            TempData["ToastType"] = "success";
            return RedirectToAction("Index");

        }

        [HttpGet]
        public async Task<IActionResult> Detail(long? id)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            if (id == null || id == 0)
            {
                return NotFound();
            }

            var student = await _context.Students
                .AsNoTracking()
                .Where(s => s.Id == id && s.User.Role == "Student")
                .Select(s => new StudentDetailReponse
                {
                    Id = s.Id,
                    UserId = s.UserId,
                    FullName = s.User.FullName,
                    BirdthOfDate = s.User.BirthOfDate,
                    Phone = s.User.Phone,
                    Email = s.User.Email,
                    Address = s.User.Address,
                    Level = s.Level,
                    Status = s.Status,
                    ParentFullName = s.Parent.FullName,
                    ParentPhone = s.Parent.Phone,
                    ParentEmail = s.Parent.Email,
                    Relationship = s.Parent.Relationship,
                    ParentAddress = s.Parent.Address,
                    Role = s.User.Role
                })
                .FirstOrDefaultAsync();

            if (student == null)
            {
                TempData["ToastMessage"] = "Student not found.";
                TempData["ToastType"] = "error";
                return RedirectToAction("Index");
            }

            var currentClassRows = await _context.Enrollments
                .AsNoTracking()
                .Where(e => e.StudentId == student.Id && e.Status == EnrollmentStatusActive)
                .Join(
                    _context.Classes.AsNoTracking(),
                    enrollment => enrollment.ClassId,
                    currentClass => currentClass.Id,
                    (enrollment, currentClass) => new
                    {
                        currentClass.Id,
                        currentClass.ClassName,
                        currentClass.CourseId
                    })
                .Join(
                    _context.Courses.AsNoTracking(),
                    currentClass => currentClass.CourseId,
                    course => course.Id,
                    (currentClass, course) => new
                    {
                        currentClass.Id,
                        currentClass.ClassName,
                        course.CourseName,
                        course.CourseCode
                    })
                .OrderBy(t => t.ClassName)
                .ToListAsync();

            student.CurrentClassText = currentClassRows.Count == 0
                ? "Chưa xếp lớp"
                : string.Join(", ", currentClassRows
                    .Select(t => string.IsNullOrWhiteSpace(t.CourseCode)
                        ? t.ClassName + " - " + t.CourseName
                        : t.ClassName + " - " + t.CourseName + " (" + t.CourseCode + ")")
                    .Distinct());

            return View(student);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(long id)
        {
            var student = await _context.Students.FirstOrDefaultAsync(s => s.Id == id);
            if (student == null)
            {
                TempData["ToastMessage"] = "Student not found.";
                TempData["ToastType"] = "error";
                return RedirectToAction("Index");
            }

            try
            {
                var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == student.UserId && u.Role == "Student");
                var parent = await _context.Parents.FirstOrDefaultAsync(p => p.Id == student.ParentId);

                _context.Students.Remove(student);

                if (parent != null)
                {
                    _context.Parents.Remove(parent);
                }

                if (user != null)
                {
                    _context.Users.Remove(user);
                }

                await _context.SaveChangesAsync();

                TempData["ToastMessage"] = "Student deleted successfully.";
                TempData["ToastType"] = "success";
            }
            catch (Exception ex)
            {
                TempData["ToastMessage"] = "Delete failed: " + ex.Message;
                TempData["ToastType"] = "error";
            }

            return RedirectToAction("Index");
        }



    }
}
