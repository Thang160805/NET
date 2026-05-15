using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Admin.Models.Course;
using TTTA.Models;

namespace TTTA.Areas.Admin.Controllers
{
    [Area("Admin")]
    public class CourseController : Controller
    {
        private const string CourseRegistrationStatusPending = "Pending";
        private const string CourseRegistrationStatusCancelled = "Cancelled";
        private const string CourseRegistrationStatusRejected = "Rejected";
        private const string CourseSelectionStatusSelected = "Selected";
        private const string CourseSelectionStatusCancelled = "Cancelled";
        private const string CourseSelectionStatusRegistered = "Registered";

        private readonly DataContext _context;

        public CourseController(DataContext dataContext)
        {
            _context = dataContext;
        }

        public async Task<IActionResult> Index(string? search, string? level, int page = 1, int pageSize = 6)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            await UpdateCourseStatusesByEndDateAsync();

            if (page < 1) page = 1;
            if (pageSize <= 0) pageSize = 6;

            var query = _context.Courses
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();
                query = query.Where(t =>
                    t.CourseName.Contains(search) ||
                    t.CourseCode.Contains(search));
            }

            if (!string.IsNullOrWhiteSpace(level))
            {
                level = level.Trim();
                query = query.Where(t =>
                    t.Level != null && t.Level.Contains(level));
            }

            var totalItems = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);
            if (totalPages > 0 && page > totalPages)
            {
                page = totalPages;
            }

            var list = await query
                .OrderBy(t => t.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(t => new CourseResponse
                {
                    Id = t.Id,
                    CourseCode = t.CourseCode,
                    CourseName = t.CourseName,
                    Level = t.Level,
                    Duration = t.Duration,
                    Price = t.Price,
                    TeacherSalary = t.TeacherSalary,
                    RegistrationEndDate = t.RegistrationEndDate,
                    EndDate = t.EndDate,
                    Status = t.Status
                })
                .ToListAsync();

            var model = new CourseIndexViewModel
            {
                Items = list,
                Search = search,
                Level = level,
                CurrentPage = page,
                PageSize = pageSize,
                TotalItems = totalItems,
                TotalPages = totalPages
            };

            return View(model);
        }

        [HttpGet]
        public IActionResult CreateCourse()
        {
            return View();
        }

        [HttpPost]
        [AutoValidateAntiforgeryToken]
        public async Task<IActionResult> CreateCourse(Courses courses)
        {
            var courseCodeExist = await _context.Courses.AnyAsync(c => c.CourseCode == courses.CourseCode);
            if (courseCodeExist)
            {
                TempData["ToastMessage"] = "Khóa học đã tồn tại";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(CreateCourse));
            }

            courses.RegistrationEndDate = NormalizeRegistrationEndDate(courses.RegistrationEndDate);
            courses.EndDate = courses.EndDate?.Date;
            courses.Status = ResolveCourseStatus(courses.RegistrationEndDate);
            courses.CreatedAt = DateTime.Now;
            courses.UpdatedAt = DateTime.Now;
            _context.Courses.Add(courses);
            await _context.SaveChangesAsync();

            TempData["ToastMessage"] = "Tạo khóa học thành công.";
            TempData["ToastType"] = "success";
            return RedirectToAction("Index");
        }

        public async Task<IActionResult> CourseDetail(long? id)
        {
            if (id == null || id == 0)
            {
                return NotFound();
            }

            await UpdateCourseStatusesByEndDateAsync();

            var courseDetail = await _context.Courses
                .Select(t => new CourseDetailReponse
                {
                    Id = t.Id,
                    CourseCode = t.CourseCode,
                    CourseName = t.CourseName,
                    Description = t.Description,
                    Level = t.Level,
                    Duration = t.Duration,
                    Price = t.Price,
                    TeacherSalary = t.TeacherSalary,
                    RegistrationEndDate = t.RegistrationEndDate,
                    EndDate = t.EndDate,
                    Status = t.Status,
                    UpdatedAt = t.UpdatedAt
                })
                .FirstOrDefaultAsync(t => t.Id == id);

            if (courseDetail == null)
            {
                return NotFound();
            }

            return View(courseDetail);
        }

        [HttpGet]
        public async Task<IActionResult> EditCourse(long? id)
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

            await UpdateCourseStatusesByEndDateAsync();

            var course = await _context.Courses
                .AsNoTracking()
                .Where(t => t.Id == id)
                .Select(t => new CourseRequest
                {
                    CourseCode = t.CourseCode,
                    CourseName = t.CourseName,
                    Description = t.Description,
                    Level = t.Level,
                    Duration = t.Duration,
                    Price = t.Price,
                    TeacherSalary = t.TeacherSalary,
                    RegistrationEndDate = t.RegistrationEndDate,
                    EndDate = t.EndDate,
                    MaxStudents = t.MaxStudents,
                    MinStudents = t.MinStudents
                })
                .FirstOrDefaultAsync();

            if (course == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy khóa học.";
                TempData["ToastType"] = "error";
                return RedirectToAction("Index");
            }

            ViewBag.CourseId = id.Value;
            return View(course);
        }

        [HttpPost]
        [AutoValidateAntiforgeryToken]
        public async Task<IActionResult> EditCourse(long id, CourseRequest courseRequest)
        {
            var courseCodeExist = await _context.Courses.AnyAsync(c => c.CourseCode == courseRequest.CourseCode && c.Id != id);
            if (courseCodeExist)
            {
                TempData["ToastMessage"] = "Khóa học đã tồn tại";
                TempData["ToastType"] = "error";
                ViewBag.CourseId = id;
                return View(courseRequest);
            }

            var course = await _context.Courses.FirstOrDefaultAsync(c => c.Id == id);
            if (course == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy khóa học.";
                TempData["ToastType"] = "error";
                return RedirectToAction("Index");
            }

            try
            {
                course.CourseCode = courseRequest.CourseCode;
                course.CourseName = courseRequest.CourseName;
                course.Description = courseRequest.Description;
                course.Level = courseRequest.Level;
                course.Duration = courseRequest.Duration;
                course.Price = courseRequest.Price;
                course.TeacherSalary = courseRequest.TeacherSalary;
                course.RegistrationEndDate = NormalizeRegistrationEndDate(courseRequest.RegistrationEndDate);
                course.EndDate = courseRequest.EndDate?.Date;
                course.MaxStudents = courseRequest.MaxStudents;
                course.MinStudents = courseRequest.MinStudents;
                course.Status = ResolveCourseStatus(course.RegistrationEndDate);
                course.UpdatedAt = DateTime.Now;

                await _context.SaveChangesAsync();

                TempData["ToastMessage"] = "Cập nhật khóa học thành công.";
                TempData["ToastType"] = "success";
                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                TempData["ToastMessage"] = "Cập nhật thất bại: " + ex.Message;
                TempData["ToastType"] = "error";
                ViewBag.CourseId = id;
                return View(courseRequest);
            }
        }

        [HttpGet]
        public IActionResult CourseSchedule(long? courseId)
        {
            return RedirectToAction("Index", "Schedule", new { area = "Admin", courseId });
        }

        public async Task<IActionResult> DeleteCourse(long? id)
        {
            if (id == null || id == 0)
            {
                TempData["ToastMessage"] = "Khóa học không hợp lệ.";
                TempData["ToastType"] = "error";
                return RedirectToAction("Index");
            }

            var course = await _context.Courses.FirstOrDefaultAsync(c => c.Id == id);
            if (course == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy khóa học.";
                TempData["ToastType"] = "error";
                return RedirectToAction("Index");
            }

            try
            {
                var classes = await _context.Classes
                    .Where(c => c.CourseId == id)
                    .ToListAsync();

                var classIds = classes.Select(c => c.Id).ToList();

                var scheduleGroups = await _context.Set<CourseScheduleGroups>()
                    .Where(sg => sg.CourseId == id)
                    .ToListAsync();

                var scheduleGroupIds = scheduleGroups.Select(sg => sg.Id).ToList();

                var courseSchedules = scheduleGroupIds.Count == 0
                    ? new List<CourseSchedules>()
                    : await _context.CourseSchedules
                        .Where(cs => scheduleGroupIds.Contains(cs.ScheduleGroupId))
                        .ToListAsync();

                var classSessions = classIds.Count == 0
                    ? new List<ClassSessions>()
                    : await _context.ClassSessions
                        .Where(cs => cs.ClassId.HasValue && classIds.Contains(cs.ClassId.Value))
                        .ToListAsync();

                var classSessionIds = classSessions.Select(cs => cs.Id).ToList();

                var enrollments = classIds.Count == 0
                    ? new List<Enrollments>()
                    : await _context.Enrollments
                        .Where(e => classIds.Contains(e.ClassId))
                        .ToListAsync();

                var attendances = classSessionIds.Count == 0
                    ? new List<Attendances>()
                    : await _context.Attendances
                        .Where(a => classSessionIds.Contains(a.ClassSessionId))
                        .ToListAsync();

                var courseRegistrations = scheduleGroupIds.Count == 0
                    ? new List<CourseRegistrations>()
                    : await _context.CourseRegistrations
                        .Where(cr => scheduleGroupIds.Contains(cr.CourseScheduleGroupId))
                        .ToListAsync();
                var courseRegistrationSelections = await _context.CourseRegistrationSelections
                    .Where(selection => selection.CourseId == id)
                    .ToListAsync();

                _context.Attendances.RemoveRange(attendances);
                _context.ClassSessions.RemoveRange(classSessions);
                _context.CourseRegistrationSelections.RemoveRange(courseRegistrationSelections);
                _context.CourseRegistrations.RemoveRange(courseRegistrations);
                _context.CourseSchedules.RemoveRange(courseSchedules);
                _context.Set<CourseScheduleGroups>().RemoveRange(scheduleGroups);
                _context.Enrollments.RemoveRange(enrollments);
                _context.Classes.RemoveRange(classes);
                _context.Courses.Remove(course);

                await _context.SaveChangesAsync();

                TempData["ToastMessage"] = "Xóa khóa học thành công.";
                TempData["ToastType"] = "success";
            }
            catch (Exception ex)
            {
                TempData["ToastMessage"] = "Xóa thất bại: " + ex.Message;
                TempData["ToastType"] = "error";
            }

            return RedirectToAction("Index");
        }

        private async Task UpdateCourseStatusesByEndDateAsync()
        {
            var now = DateTime.Now;
            var courses = await _context.Courses
                .Where(c => c.RegistrationEndDate.HasValue)
                .ToListAsync();

            var expiredCourseIds = courses
                .Where(course => course.RegistrationEndDate.HasValue && course.RegistrationEndDate.Value <= now)
                .Select(course => course.Id)
                .ToList();
            var hasChanges = await FinalizeCourseSelectionsAsync(expiredCourseIds);
            foreach (var course in courses)
            {
                var resolvedStatus = ResolveCourseStatus(course.RegistrationEndDate, now);
                if (course.Status == resolvedStatus)
                {
                    continue;
                }

                course.Status = resolvedStatus;
                course.UpdatedAt = now;
                hasChanges = true;
            }

            if (hasChanges)
            {
                await _context.SaveChangesAsync();
            }
        }

        private async Task<bool> FinalizeCourseSelectionsAsync(List<long> courseIds)
        {
            if (courseIds.Count == 0)
            {
                return false;
            }

            var selections = await _context.CourseRegistrationSelections
                .Where(t => courseIds.Contains(t.CourseId) &&
                            t.Status == CourseSelectionStatusSelected)
                .OrderByDescending(t => t.SelectedAt)
                .ThenByDescending(t => t.Id)
                .ToListAsync();
            if (selections.Count == 0)
            {
                return false;
            }

            var latestSelectionIds = selections
                .GroupBy(t => new { t.CourseId, t.StudentId })
                .Select(t => t.First().Id)
                .ToHashSet();
            var selectionsToFinalize = selections
                .Where(t => latestSelectionIds.Contains(t.Id))
                .ToList();
            var scheduleGroupIds = selectionsToFinalize
                .Select(t => t.CourseScheduleGroupId)
                .Distinct()
                .ToList();
            var studentIds = selectionsToFinalize
                .Select(t => t.StudentId)
                .Distinct()
                .ToList();
            var registrations = await _context.CourseRegistrations
                .Where(t => scheduleGroupIds.Contains(t.CourseScheduleGroupId) &&
                            studentIds.Contains(t.StudentId))
                .ToListAsync();
            var registrationLookup = registrations
                .GroupBy(t => new { t.CourseScheduleGroupId, t.StudentId })
                .ToDictionary(t => t.Key, t => t.First());
            var now = DateTime.Now;
            var hasChanges = false;

            foreach (var oldSelection in selections.Where(t => !latestSelectionIds.Contains(t.Id)))
            {
                oldSelection.Status = CourseSelectionStatusCancelled;
                hasChanges = true;
            }

            foreach (var selection in selectionsToFinalize)
            {
                var key = new { selection.CourseScheduleGroupId, selection.StudentId };
                if (!registrationLookup.TryGetValue(key, out var registration))
                {
                    registration = new CourseRegistrations
                    {
                        CourseScheduleGroupId = selection.CourseScheduleGroupId,
                        StudentId = selection.StudentId
                    };
                    _context.CourseRegistrations.Add(registration);
                    registrationLookup[key] = registration;
                }

                registration.Status = CourseRegistrationStatusPending;
                registration.RegisteredAt = selection.SelectedAt == default ? now : selection.SelectedAt;
                selection.Status = CourseSelectionStatusRegistered;
                hasChanges = true;
            }

            return hasChanges;
        }

        private static DateTime? NormalizeRegistrationEndDate(DateTime? registrationEndDate)
        {
            if (!registrationEndDate.HasValue)
            {
                return null;
            }

            return registrationEndDate.Value.Date.AddDays(1).AddTicks(-1);
        }

        private static string ResolveCourseStatus(DateTime? registrationEndDate)
        {
            return ResolveCourseStatus(registrationEndDate, DateTime.Now);
        }

        private static string ResolveCourseStatus(DateTime? registrationEndDate, DateTime now)
        {
            return registrationEndDate.HasValue && registrationEndDate.Value <= now
                ? "ClosedRegistration"
                : "OpenRegistration";
        }
    }
}
