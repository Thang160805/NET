using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Student.Models.Course;
using TTTA.Areas.Student.Models.RegistrationCourse;
using TTTA.Models;

namespace TTTA.Areas.Student.Controllers
{
    [Area("Student")]
    public class CourseController : Controller
    {
        private const string CourseStatusOpenRegistration = "OpenRegistration";
        private const string CourseStatusOpenRegistion = "OpenRegistion";
        private const string CourseStatusClosedRegistration = "ClosedRegistration";
        private const string StudentStatusActive = "Active";
        private const string StudentStatusInactive = "Inactive";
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

        [HttpGet]
        public async Task<IActionResult> Index(string? search, string? level)
        {
            var studentSession = GetCurrentStudentSession();
            if (!studentSession.IsValid)
            {
                return RedirectToAction("Login", "Account", new { area = "" });
            }

            await UpdateCourseStatusesByEndDateAsync();

            var studentProfileId = await GetStudentProfileIdAsync(studentSession.UserId);
            var items = await BuildCourseItemsAsync(studentProfileId, search, level);
            var levelOptions = await _context.Courses
                .AsNoTracking()
                .Where(t =>
                    (t.Status == CourseStatusOpenRegistration || t.Status == CourseStatusOpenRegistion) &&
                    !string.IsNullOrWhiteSpace(t.Level))
                .Select(t => t.Level)
                .Distinct()
                .OrderBy(t => t)
                .ToListAsync();

            var nearestSchedule = GetNearestSchedule(items.SelectMany(t => t.Schedules).ToList());

            var model = new StudentCourseIndexViewModel
            {
                Items = items,
                Search = search,
                Level = level,
                LevelOptions = levelOptions,
                Summary = new StudentCourseSummaryResponse
                {
                    TotalCourses = items.Count,
                    TotalSchedules = items.Sum(t => t.TotalScheduleCount),
                    RegisteredCourses = items.Count(t => t.IsRegistered),
                    NearestScheduleText = nearestSchedule == null
                        ? "Chưa có lịch cụm phù hợp"
                        : nearestSchedule.ScheduleText + " • " + nearestSchedule.NextOccurrenceText
                }
            };

            return View("Index", model);
        }

        [HttpGet]
        public async Task<IActionResult> DetailCourse(long? id)
        {
            var studentSession = GetCurrentStudentSession();
            if (!studentSession.IsValid)
            {
                return RedirectToAction("Login", "Account", new { area = "" });
            }

            if (!id.HasValue || id.Value == 0)
            {
                TempData["ToastMessage"] = "Khóa học không hợp lệ.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index));
            }

            await UpdateCourseStatusesByEndDateAsync();

            var studentProfileId = await GetStudentProfileIdAsync(studentSession.UserId);
            var items = await BuildCourseItemsAsync(studentProfileId, null, null);
            var course = items.FirstOrDefault(t => t.Id == id.Value);

            if (course == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy khóa học.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index));
            }

            var model = new StudentCourseDetailResponse
            {
                Id = course.Id,
                CourseCode = course.CourseCode,
                CourseName = course.CourseName,
                Description = course.Description,
                Level = course.Level,
                Duration = course.Duration,
                Price = course.Price,
                MaxStudents = course.MaxStudents,
                MinStudents = course.MinStudents,
                Status = course.Status,
                StatusText = course.StatusText,
                StatusClass = course.StatusClass,
                IsRegistered = course.IsRegistered,
                RegistrationText = course.RegistrationText,
                ScheduleSummary = course.ScheduleSummary,
                Schedules = course.Schedules
            };

            return View("DetailCourse", model);
        }

        [HttpGet]
        public async Task<IActionResult> RegistrationCourse(long courseId, long courseScheduleId)
        {
            var studentSession = GetCurrentStudentSession();
            if (!studentSession.IsValid)
            {
                return RedirectToAction("Login", "Account", new { area = "" });
            }

            if (courseId == 0 || courseScheduleId == 0)
            {
                TempData["ToastMessage"] = "Lịch cụm không hợp lệ.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index));
            }

            await UpdateCourseStatusesByEndDateAsync();

            var model = await BuildRegistrationCourseModelAsync(studentSession.UserId, courseId, courseScheduleId);
            if (model == null)
            {
                TempData["ToastMessage"] = "Không thể đăng ký lịch cụm này.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(DetailCourse), new { id = courseId });
            }

            return View("RegisterCourse", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveRegistrationCourse(RegistrationCourseRequest request)
        {
            var studentSession = GetCurrentStudentSession();
            if (!studentSession.IsValid)
            {
                return RedirectToAction("Login", "Account", new { area = "" });
            }

            await UpdateCourseStatusesByEndDateAsync();

            var errorMessage = ValidateRegistrationCourseRequest(request);
            if (!string.IsNullOrWhiteSpace(errorMessage))
            {
                var errorModel = await BuildRegistrationCourseModelAsync(studentSession.UserId, request.CourseId, request.CourseScheduleId, request);
                TempData["ToastMessage"] = errorMessage;
                TempData["ToastType"] = "error";
                return errorModel == null
                    ? RedirectToAction(nameof(Index))
                    : View("RegisterCourse", errorModel);
            }

            var course = await _context.Courses
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == request.CourseId);

            if (course == null || !IsOpenRegistrationStatus(course.Status))
            {
                TempData["ToastMessage"] = "Khóa học hiện không mở đăng ký.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index));
            }

            var scheduleGroup = await _context.CourseScheduleGroups
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == request.CourseScheduleId && t.CourseId == request.CourseId);

            if (scheduleGroup == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy lịch cụm để đăng ký.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(DetailCourse), new { id = request.CourseId });
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            var now = DateTime.Now;
            var student = await _context.Students
                .FirstOrDefaultAsync(t => t.UserId == studentSession.UserId);

            var activeOfficialRegistration = student == null
                ? null
                : await _context.CourseRegistrations
                    .Join(
                        _context.CourseScheduleGroups.AsNoTracking().Where(sg => sg.CourseId == request.CourseId),
                        registration => registration.CourseScheduleGroupId,
                        scheduleGroup => scheduleGroup.Id,
                        (registration, scheduleGroup) => registration)
                    .FirstOrDefaultAsync(t =>
                        t.StudentId == student.Id &&
                        t.Status != CourseRegistrationStatusCancelled &&
                        t.Status != CourseRegistrationStatusRejected);

            var activeSelection = student == null
                ? null
                : await _context.CourseRegistrationSelections
                    .FirstOrDefaultAsync(t =>
                        t.CourseId == request.CourseId &&
                        t.StudentId == student.Id &&
                        t.Status == CourseSelectionStatusSelected);

            if (activeOfficialRegistration != null)
            {
                TempData["ToastMessage"] = "Lịch đăng ký của bạn đã được chốt chính thức, không thể đổi lịch.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(DetailCourse), new { id = request.CourseId });
            }

            var selectedStudentCount = await GetSelectedStudentCountAsync(request.CourseScheduleId);
            var isCurrentSelection = activeSelection != null && activeSelection.CourseScheduleGroupId == request.CourseScheduleId;
            if (selectedStudentCount >= course.MaxStudents && !isCurrentSelection)
            {
                var fullModel = await BuildRegistrationCourseModelAsync(studentSession.UserId, request.CourseId, request.CourseScheduleId, request);
                TempData["ToastMessage"] = "Lịch cụm này đã đủ số lượng tối đa.";
                TempData["ToastType"] = "error";
                return fullModel == null
                    ? RedirectToAction(nameof(DetailCourse), new { id = request.CourseId })
                    : View("RegisterCourse", fullModel);
            }

            Parents? parent;
            if (student == null)
            {
                parent = new Parents
                {
                    FullName = request.ParentFullName.Trim(),
                    Phone = request.ParentPhone.Trim(),
                    Email = (request.ParentEmail ?? string.Empty).Trim(),
                    Relationship = (request.Relationship ?? string.Empty).Trim(),
                    Address = (request.ParentAddress ?? string.Empty).Trim(),
                    CreatedAt = now,
                    UpdatedAt = now
                };

                _context.Parents.Add(parent);
                await _context.SaveChangesAsync();

                student = new Students
                {
                    UserId = studentSession.UserId,
                    ParentId = parent.Id,
                    Level = request.Level.Trim(),
                    Status = StudentStatusInactive,
                    CreatedAt = now,
                    UpdatedAt = now
                };

                _context.Students.Add(student);
                await _context.SaveChangesAsync();
            }
            else
            {
                parent = await _context.Parents.FirstOrDefaultAsync(t => t.Id == student.ParentId);
                if (parent == null)
                {
                    parent = new Parents
                    {
                        CreatedAt = now,
                        UpdatedAt = now
                    };

                    _context.Parents.Add(parent);
                    await _context.SaveChangesAsync();
                    student.ParentId = parent.Id;
                }

                parent.FullName = request.ParentFullName.Trim();
                parent.Phone = request.ParentPhone.Trim();
                parent.Email = (request.ParentEmail ?? string.Empty).Trim();
                parent.Relationship = (request.Relationship ?? string.Empty).Trim();
                parent.Address = (request.ParentAddress ?? string.Empty).Trim();
                parent.UpdatedAt = now;

                student.Level = request.Level.Trim();
                if (string.IsNullOrWhiteSpace(student.Status))
                {
                    student.Status = StudentStatusInactive;
                }
                student.UpdatedAt = now;
            }

            var existingSelections = await _context.CourseRegistrationSelections
                .Where(t => t.CourseId == request.CourseId && t.StudentId == student.Id)
                .ToListAsync();

            var hasOpenedClass = false;

            if (hasOpenedClass)
            {
                TempData["ToastMessage"] = "Khóa học này đã chốt đăng ký, không thể đổi lịch.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(DetailCourse), new { id = request.CourseId });
            }

            foreach (var oldSelection in existingSelections.Where(t => t.CourseScheduleGroupId != request.CourseScheduleId &&
                                                                       t.Status == CourseSelectionStatusSelected))
            {
                oldSelection.Status = CourseSelectionStatusCancelled;
            }

            var selection = existingSelections
                .Where(t => t.CourseScheduleGroupId == request.CourseScheduleId &&
                            t.Status != CourseSelectionStatusRegistered)
                .OrderByDescending(t => t.SelectedAt)
                .FirstOrDefault();

            if (selection == null)
            {
                selection = new CourseRegistrationSelections
                {
                    CourseId = request.CourseId,
                    StudentId = student.Id,
                    CourseScheduleGroupId = request.CourseScheduleId
                };

                _context.CourseRegistrationSelections.Add(selection);
            }

            selection.Status = CourseSelectionStatusSelected;
            selection.SelectedAt = now;

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["ToastMessage"] = "Đã lưu lựa chọn lịch cụm. Bạn có thể đổi lịch khi khóa còn mở đăng ký.";
            TempData["ToastType"] = "success";
            return RedirectToAction(nameof(DetailCourse), new { id = request.CourseId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelSelection(long courseId)
        {
            var studentSession = GetCurrentStudentSession();
            if (!studentSession.IsValid)
            {
                return RedirectToAction("Login", "Account", new { area = "" });
            }

            var studentProfileId = await GetStudentProfileIdAsync(studentSession.UserId);
            if (!studentProfileId.HasValue)
            {
                TempData["ToastMessage"] = "Không tìm thấy hồ sơ học viên.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(DetailCourse), new { id = courseId });
            }

            await UpdateCourseStatusesByEndDateAsync();

            var course = await _context.Courses
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == courseId);
            if (course == null || !IsOpenRegistrationStatus(course.Status))
            {
                TempData["ToastMessage"] = "Khóa học đã hết hạn đăng ký, không thể hủy lựa chọn.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(DetailCourse), new { id = courseId });
            }

            var selections = await _context.CourseRegistrationSelections
                .Where(t => t.CourseId == courseId &&
                            t.StudentId == studentProfileId.Value &&
                            t.Status == CourseSelectionStatusSelected)
                .ToListAsync();

            if (selections.Count == 0)
            {
                TempData["ToastMessage"] = "Không tìm thấy lịch cụm đã chọn.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(DetailCourse), new { id = courseId });
            }

            var activeScheduleGroupIds = selections
                .Select(t => t.CourseScheduleGroupId)
                .Distinct()
                .ToList();

            var hasOpenedClass = await _context.Classes
                .AsNoTracking()
                .AnyAsync(classes => activeScheduleGroupIds.Contains(classes.ScheduleGroupId) &&
                                     classes.Status != "Cancelled");

            if (hasOpenedClass)
            {
                TempData["ToastMessage"] = "Lá»‹ch nÃ y Ä‘Ã£ táº¡o lá»›p, khÃ´ng thá»ƒ há»§y Ä‘Äƒng kÃ½.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(DetailCourse), new { id = courseId });
            }

            foreach (var selection in selections)
            {
                selection.Status = CourseSelectionStatusCancelled;
            }
            await _context.SaveChangesAsync();

            TempData["ToastMessage"] = "Đã hủy lựa chọn lịch cụm.";
            TempData["ToastType"] = "success";
            return RedirectToAction(nameof(DetailCourse), new { id = courseId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(long courseId, long courseScheduleId)
        {
            var studentSession = GetCurrentStudentSession();
            if (!studentSession.IsValid)
            {
                return RedirectToAction("Login", "Account", new { area = "" });
            }

            var studentProfileId = await GetStudentProfileIdAsync(studentSession.UserId);
            if (!studentProfileId.HasValue)
            {
                TempData["ToastMessage"] = "Tài khoản này chưa có hồ sơ học viên để tham gia khóa học.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(DetailCourse), new { id = courseId });
            }

            await UpdateCourseStatusesByEndDateAsync();

            var scheduleGroup = await _context.Set<CourseScheduleGroups>()
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == courseScheduleId && t.CourseId == courseId);

            if (scheduleGroup == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy lịch cụm để đăng ký.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(DetailCourse), new { id = courseId });
            }

            var course = await _context.Courses
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == courseId);

            if (course == null || !IsOpenRegistrationStatus(course.Status))
            {
                TempData["ToastMessage"] = "Khóa học hiện không mở đăng ký.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(DetailCourse), new { id = courseId });
            }

            var courseScheduleGroupIds = await _context.CourseScheduleGroups
                .AsNoTracking()
                .Where(t => t.CourseId == courseId)
                .Select(t => t.Id)
                .ToListAsync();
            var officialRegistration = await _context.CourseRegistrations
                .AsNoTracking()
                .FirstOrDefaultAsync(t => courseScheduleGroupIds.Contains(t.CourseScheduleGroupId) &&
                                          t.StudentId == studentProfileId.Value &&
                                          t.Status != CourseRegistrationStatusCancelled &&
                                          t.Status != CourseRegistrationStatusRejected);
            if (officialRegistration != null)
            {
                TempData["ToastMessage"] = "Lịch đăng ký của bạn đã được chốt chính thức, không thể đổi lịch.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(DetailCourse), new { id = courseId });
            }

            var registration = await _context.CourseRegistrations
                .FirstOrDefaultAsync(t => t.CourseScheduleGroupId == courseScheduleId && t.StudentId == studentProfileId.Value);

            if (registration != null &&
                registration.Status != CourseRegistrationStatusCancelled &&
                registration.Status != CourseRegistrationStatusRejected)
            {
                TempData["ToastMessage"] = "Bạn đã đăng ký lịch cụm này rồi.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(DetailCourse), new { id = courseId });
            }

            var registeredStudentCount = await GetSelectedStudentCountAsync(courseScheduleId);

            if (registeredStudentCount >= course.MaxStudents)
            {
                TempData["ToastMessage"] = "Lịch cụm này đã đủ số lượng tối đa, không thể đăng ký thêm.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(DetailCourse), new { id = courseId });
            }

            var selections = await _context.CourseRegistrationSelections
                .Where(t => t.CourseId == courseId && t.StudentId == studentProfileId.Value)
                .ToListAsync();

            foreach (var oldSelection in selections.Where(t => t.CourseScheduleGroupId != courseScheduleId &&
                                                               t.Status == CourseSelectionStatusSelected))
            {
                oldSelection.Status = CourseSelectionStatusCancelled;
            }

            var selection = selections
                .Where(t => t.CourseScheduleGroupId == courseScheduleId &&
                            t.Status != CourseSelectionStatusRegistered)
                .OrderByDescending(t => t.SelectedAt)
                .FirstOrDefault();

            if (selection == null)
            {
                selection = new CourseRegistrationSelections
                {
                    CourseId = courseId,
                    CourseScheduleGroupId = courseScheduleId,
                    StudentId = studentProfileId.Value
                };

                _context.CourseRegistrationSelections.Add(selection);
            }

            selection.Status = CourseSelectionStatusSelected;
            selection.SelectedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            TempData["ToastMessage"] = "Đã lưu đăng ký tạm thời. Bạn có thể hủy khi khóa còn trong hạn đăng ký.";
            TempData["ToastType"] = "success";
            return RedirectToAction(nameof(DetailCourse), new { id = courseId });
        }

        private StudentSessionResult GetCurrentStudentSession()
        {
            var role = HttpContext.Session.GetString("StudentRole");
            if (role != "Student")
            {
                TempData["ToastMessage"] = "Phiên đăng nhập không hợp lệ.";
                TempData["ToastType"] = "error";
                return new StudentSessionResult();
            }

            var studentUserIdText = HttpContext.Session.GetString("StudentId");
            if (string.IsNullOrWhiteSpace(studentUserIdText) || !long.TryParse(studentUserIdText, out var studentUserId))
            {
                TempData["ToastMessage"] = "Không xác định được học viên hiện tại.";
                TempData["ToastType"] = "error";
                return new StudentSessionResult();
            }

            return new StudentSessionResult
            {
                IsValid = true,
                UserId = studentUserId
            };
        }

        private async Task<long?> GetStudentProfileIdAsync(long userId)
        {
            return await _context.Students
                .AsNoTracking()
                .Where(t => t.UserId == userId)
                .Select(t => (long?)t.Id)
                .FirstOrDefaultAsync();
        }

        private async Task<RegistrationCourseResponse?> BuildRegistrationCourseModelAsync(
            long userId,
            long courseId,
            long courseScheduleId,
            RegistrationCourseRequest? request = null)
        {
            var course = await _context.Courses
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == courseId);

            if (course == null || !IsOpenRegistrationStatus(course.Status))
            {
                return null;
            }

            var scheduleGroup = await _context.CourseScheduleGroups
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == courseScheduleId && t.CourseId == courseId);

            if (scheduleGroup == null)
            {
                return null;
            }

            var scheduleRows = await _context.CourseSchedules
                .AsNoTracking()
                .Where(t => t.ScheduleGroupId == courseScheduleId)
                .ToListAsync();

            var orderedRows = scheduleRows
                .OrderBy(t => GetDayOrder(t.DayOfWeek))
                .ThenBy(t => t.StartTime)
                .ToList();
            var nextRow = orderedRows
                .OrderBy(t => GetNextOccurrenceDateTime(t.DayOfWeek, t.StartTime, DateTime.Now))
                .FirstOrDefault();
            var dayText = BuildCompactDayText(orderedRows.Select(t => t.DayOfWeek).ToList());
            var timeText = BuildGroupedTimeText(orderedRows);
            var scheduleText = BuildGroupedScheduleText(scheduleGroup.GroupName, dayText, timeText);
            var teacherName = "ChÆ°a phÃ¢n cÃ´ng";
            if (scheduleGroup.TeacherId.HasValue)
            {
                teacherName = await _context.Teachers
                    .AsNoTracking()
                    .Include(t => t.User)
                    .Where(t => t.Id == scheduleGroup.TeacherId.Value)
                    .Select(t => t.User.FullName)
                    .FirstOrDefaultAsync()
                    ?? "ChÆ°a cáº­p nháº­t";
            }

            var user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == userId);

            var student = await _context.Students
                .AsNoTracking()
                .Include(t => t.Parent)
                .FirstOrDefaultAsync(t => t.UserId == userId);

            var currentRegistration = student == null
                ? null
                : await _context.CourseRegistrations
                    .AsNoTracking()
                    .Join(
                        _context.CourseScheduleGroups.AsNoTracking().Where(sg => sg.CourseId == courseId),
                        registration => registration.CourseScheduleGroupId,
                        scheduleGroup => scheduleGroup.Id,
                        (registration, scheduleGroup) => registration)
                    .FirstOrDefaultAsync(t =>
                        t.StudentId == student.Id &&
                        t.Status != CourseRegistrationStatusCancelled &&
                        t.Status != CourseRegistrationStatusRejected);
            var currentSelection = student == null
                ? null
                : await _context.CourseRegistrationSelections
                    .AsNoTracking()
                    .FirstOrDefaultAsync(t =>
                        t.CourseId == courseId &&
                        t.StudentId == student.Id &&
                        t.Status == CourseSelectionStatusSelected);

            var currentScheduleGroupId = currentSelection?.CourseScheduleGroupId ?? currentRegistration?.CourseScheduleGroupId;
            var currentSelectionText = !currentScheduleGroupId.HasValue
                ? ""
                : await BuildSelectionScheduleTextAsync(currentScheduleGroupId.Value);
            var selectedStudentCount = await GetSelectedStudentCountAsync(courseScheduleId);
            var formRequest = request ?? new RegistrationCourseRequest
            {
                CourseId = courseId,
                CourseScheduleId = courseScheduleId,
                Level = ResolveStudentLevel(student?.Level ?? course.Level),
                ParentFullName = student?.Parent?.FullName ?? "",
                ParentPhone = student?.Parent?.Phone ?? "",
                ParentEmail = student?.Parent?.Email ?? "",
                Relationship = student?.Parent?.Relationship ?? "",
                ParentAddress = student?.Parent?.Address ?? ""
            };

            formRequest.CourseId = courseId;
            formRequest.CourseScheduleId = courseScheduleId;
            formRequest.Level = ResolveStudentLevel(formRequest.Level);

            return new RegistrationCourseResponse
            {
                Request = formRequest,
                CourseCode = course.CourseCode,
                CourseName = course.CourseName,
                CourseLevel = course.Level,
                ScheduleText = scheduleText,
                TeacherName = teacherName,
                DayText = dayText,
                TimeText = timeText,
                NextOccurrenceText = nextRow == null ? "Chưa cập nhật" : GetNextOccurrenceText(nextRow.DayOfWeek, nextRow.StartTime),
                StudentName = user?.FullName ?? "Chưa cập nhật",
                StudentEmail = user?.Email ?? "",
                StudentPhone = user?.Phone ?? "",
                HasStudentProfile = student != null,
                HasCurrentSelection = currentSelection != null || currentRegistration != null,
                CurrentSelectionText = currentSelectionText,
                SelectedStudentCount = selectedStudentCount,
                RemainingSlots = Math.Max(0, course.MaxStudents - selectedStudentCount),
                MaxStudents = course.MaxStudents,
                MinStudents = course.MinStudents
            };
        }

        private async Task<string> BuildSelectionScheduleTextAsync(long courseScheduleId)
        {
            var scheduleGroup = await _context.CourseScheduleGroups
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == courseScheduleId);

            if (scheduleGroup == null)
            {
                return "Chưa cập nhật";
            }

            var scheduleRows = await _context.CourseSchedules
                .AsNoTracking()
                .Where(t => t.ScheduleGroupId == courseScheduleId)
                .ToListAsync();

            var dayText = BuildCompactDayText(scheduleRows.Select(t => t.DayOfWeek).ToList());
            var timeText = BuildGroupedTimeText(scheduleRows);
            return BuildGroupedScheduleText(scheduleGroup.GroupName, dayText, timeText);
        }

        private async Task<int> GetSelectedStudentCountAsync(long courseScheduleId)
        {
            var officialStudentIds = await _context.CourseRegistrations
                .AsNoTracking()
                .Where(t => t.CourseScheduleGroupId == courseScheduleId &&
                            t.Status != CourseRegistrationStatusCancelled &&
                            t.Status != CourseRegistrationStatusRejected)
                .Select(t => t.StudentId)
                .Distinct()
                .ToListAsync();

            var temporaryStudentIds = await _context.CourseRegistrationSelections
                .AsNoTracking()
                .Where(t => t.CourseScheduleGroupId == courseScheduleId &&
                            t.Status == CourseSelectionStatusSelected)
                .Select(t => t.StudentId)
                .Distinct()
                .ToListAsync();

            return officialStudentIds
                .Concat(temporaryStudentIds)
                .Distinct()
                .Count();
        }

        private static string ValidateRegistrationCourseRequest(RegistrationCourseRequest request)
        {
            if (request.CourseId == 0 || request.CourseScheduleId == 0)
            {
                return "Lịch cụm không hợp lệ.";
            }

            if (!IsValidStudentLevel(request.Level))
            {
                return "Trình độ học viên không hợp lệ.";
            }

            if (string.IsNullOrWhiteSpace(request.ParentFullName))
            {
                return "Vui lòng nhập họ tên phụ huynh.";
            }

            if (string.IsNullOrWhiteSpace(request.ParentPhone))
            {
                return "Vui lòng nhập số điện thoại phụ huynh.";
            }

            return "";
        }

        private static bool IsValidStudentLevel(string? level)
        {
            return ResolveStudentLevel(level) == (level ?? string.Empty).Trim();
        }

        private static string ResolveStudentLevel(string? level)
        {
            return (level ?? string.Empty).Trim() switch
            {
                "Beginner" => "Beginner",
                "Elementary" => "Elementary",
                "Intermediate" => "Intermediate",
                "Advanced" => "Advanced",
                _ => "Beginner"
            };
        }

        private async Task UpdateCourseStatusesByEndDateAsync()
        {
            var now = DateTime.Now;
            var courses = await _context.Courses
                .Where(t =>
                    t.RegistrationEndDate.HasValue &&
                    t.RegistrationEndDate.Value <= now)
                .ToListAsync();

            if (courses.Count == 0)
            {
                return;
            }

            var hasChanges = await FinalizeCourseSelectionsAsync(courses.Select(t => t.Id).ToList());
            foreach (var course in courses)
            {
                if (course.Status == CourseStatusClosedRegistration)
                {
                    continue;
                }

                course.Status = CourseStatusClosedRegistration;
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

        private async Task<List<StudentCourseResponse>> BuildCourseItemsAsync(long? studentId, string? search, string? level)
        {
            var query = _context.Courses
                .AsNoTracking()
                .Where(t => t.Status == CourseStatusOpenRegistration ||
                            t.Status == CourseStatusOpenRegistion ||
                            t.Status == CourseStatusClosedRegistration)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();
                query = query.Where(t =>
                    t.CourseName.Contains(search) ||
                    t.CourseCode.Contains(search) ||
                    t.Description.Contains(search));
            }

            if (!string.IsNullOrWhiteSpace(level))
            {
                level = level.Trim();
                query = query.Where(t => t.Level == level);
            }

            var courses = await query
                .OrderBy(t => t.CourseName)
                .Select(t => new
                {
                    t.Id,
                    t.CourseCode,
                    t.CourseName,
                    t.Description,
                    t.Level,
                    t.Duration,
                    t.Price,
                    t.MaxStudents,
                    t.MinStudents,
                    t.Status
                })
                .ToListAsync();

            var courseIds = courses.Select(t => t.Id).ToList();
            if (courseIds.Count == 0)
            {
                return new List<StudentCourseResponse>();
            }

            var courseCapacityLookup = courses.ToDictionary(
                t => t.Id,
                t => new
                {
                    t.MinStudents,
                    t.MaxStudents
                });
            var courseStatusLookup = courses.ToDictionary(t => t.Id, t => t.Status);

            var scheduleGroups = await _context.Set<CourseScheduleGroups>()
                .AsNoTracking()
                .Where(t => courseIds.Contains(t.CourseId))
                .Select(t => new
                {
                    t.Id,
                    t.CourseId,
                    t.TeacherId,
                    t.GroupName
                })
                .ToListAsync();

            var scheduleGroupIds = scheduleGroups.Select(t => t.Id).ToList();
            if (scheduleGroupIds.Count == 0)
            {
                return courses
                    .Select(t => new StudentCourseResponse
                    {
                        Id = t.Id,
                        CourseCode = t.CourseCode,
                        CourseName = t.CourseName,
                        Description = t.Description,
                        Level = t.Level,
                        Duration = t.Duration,
                        Price = t.Price,
                        MaxStudents = t.MaxStudents,
                        MinStudents = t.MinStudents,
                        Status = t.Status,
                        StatusText = GetCourseStatusText(t.Status),
                        StatusClass = GetCourseStatusClass(t.Status),
                        TotalScheduleCount = 0,
                        ScheduleSummary = "Chưa có lịch cụm",
                        IsRegistered = false,
                        RegistrationText = "Chưa đăng ký"
                    })
                    .ToList();
            }

            var scheduleGroupLookup = scheduleGroups.ToDictionary(
                t => t.Id,
                t => new
                {
                    t.CourseId,
                    t.TeacherId,
                    t.GroupName
                });

            var teacherIds = scheduleGroups
                .Where(t => t.TeacherId.HasValue)
                .Select(t => t.TeacherId!.Value)
                .Distinct()
                .ToList();
            var teacherLookup = teacherIds.Count == 0
                ? new Dictionary<long, string>()
                : await _context.Teachers
                    .AsNoTracking()
                    .Include(t => t.User)
                    .Where(t => teacherIds.Contains(t.Id))
                    .ToDictionaryAsync(t => t.Id, t => t.User.FullName);

            var scheduleRows = await _context.CourseSchedules
                .AsNoTracking()
                .Where(t => scheduleGroupIds.Contains(t.ScheduleGroupId))
                .ToListAsync();

            var registrationRows = await _context.CourseRegistrations
                .AsNoTracking()
                .Where(t => scheduleGroupIds.Contains(t.CourseScheduleGroupId) &&
                            t.Status != CourseRegistrationStatusCancelled &&
                            t.Status != CourseRegistrationStatusRejected)
                .Select(t => new
                {
                    t.CourseScheduleGroupId,
                    t.StudentId
                })
                .ToListAsync();
            var selectionRows = await _context.CourseRegistrationSelections
                .AsNoTracking()
                .Where(t => scheduleGroupIds.Contains(t.CourseScheduleGroupId) &&
                            t.Status == CourseSelectionStatusSelected)
                .Select(t => new
                {
                    t.CourseScheduleGroupId,
                    t.StudentId
                })
                .ToListAsync();
            var countedRows = registrationRows
                .Concat(selectionRows)
                .ToList();

            var registrationCountLookup = countedRows
                .GroupBy(t => t.CourseScheduleGroupId)
                .ToDictionary(t => t.Key, t => t.Select(x => x.StudentId).Distinct().Count());

            var studentRegisteredGroupIds = !studentId.HasValue
                ? new HashSet<long>()
                : registrationRows
                    .Where(t => t.StudentId == studentId.Value)
                    .Select(t => t.CourseScheduleGroupId)
                    .Distinct()
                    .ToHashSet();
            var studentSelectedGroupIds = !studentId.HasValue
                ? new HashSet<long>()
                : selectionRows
                    .Where(t => t.StudentId == studentId.Value)
                    .Select(t => t.CourseScheduleGroupId)
                    .Distinct()
                    .ToHashSet();

            var scheduleLookup = scheduleRows
                .Where(t => scheduleGroupLookup.ContainsKey(t.ScheduleGroupId))
                .GroupBy(t => scheduleGroupLookup[t.ScheduleGroupId].CourseId)
                .ToDictionary(
                    t => t.Key,
                    t => t
                        .GroupBy(x => x.ScheduleGroupId)
                        .Select(groupRows =>
                        {
                            var group = scheduleGroupLookup[groupRows.Key];
                            var capacity = courseCapacityLookup[group.CourseId];
                            var rows = groupRows
                                .OrderBy(x => GetDayOrder(x.DayOfWeek))
                                .ThenBy(x => x.StartTime)
                                .ToList();

                            return BuildScheduleResponse(
                                groupRows.Key,
                                group.CourseId,
                                group.GroupName,
                                group.TeacherId.HasValue
                                    ? teacherLookup.GetValueOrDefault(group.TeacherId.Value, "ChÆ°a cáº­p nháº­t")
                                    : "ChÆ°a phÃ¢n cÃ´ng",
                                rows,
                                capacity.MinStudents,
                                capacity.MaxStudents,
                                registrationCountLookup.GetValueOrDefault(groupRows.Key),
                                studentRegisteredGroupIds.Contains(groupRows.Key),
                                studentSelectedGroupIds.Contains(groupRows.Key),
                                IsOpenRegistrationStatus(courseStatusLookup.GetValueOrDefault(group.CourseId, "")));
                        })
                        .OrderBy(x => GetNextOccurrenceDateTime(x.DayOfWeek, x.StartTime, DateTime.Now))
                        .ThenBy(x => x.Id)
                        .ToList());

            return courses
                .Select(t =>
                {
                    var schedules = scheduleLookup.GetValueOrDefault(t.Id, new List<StudentCourseScheduleResponse>());

                    return new StudentCourseResponse
                    {
                        Id = t.Id,
                        CourseCode = t.CourseCode,
                        CourseName = t.CourseName,
                        Description = t.Description,
                        Level = t.Level,
                        Duration = t.Duration,
                        Price = t.Price,
                        MaxStudents = t.MaxStudents,
                        MinStudents = t.MinStudents,
                        Status = t.Status,
                        StatusText = GetCourseStatusText(t.Status),
                        StatusClass = GetCourseStatusClass(t.Status),
                        TotalScheduleCount = schedules.Count,
                        ScheduleSummary = schedules.Count == 0
                            ? "Chưa có lịch cụm"
                            : string.Join(" • ", schedules.Select(x => x.ScheduleText)),
                        IsRegistered = schedules.Any(x => x.IsRegistered),
                        RegistrationText = schedules.Any(x => x.IsRegistered) ? "Đã chọn lịch" : "Chưa đăng ký",
                        Schedules = schedules
                    };
                })
                .ToList();
        }

        private static StudentCourseScheduleResponse BuildScheduleResponse(
            long scheduleGroupId,
            long courseId,
            string groupName,
            string teacherName,
            List<CourseSchedules> rows,
            int minStudents,
            int maxStudents,
            int registeredStudentCount,
            bool isOfficialRegistration,
            bool isTemporarySelection,
            bool isRegistrationOpen)
        {
            var orderedRows = rows
                .OrderBy(t => GetDayOrder(t.DayOfWeek))
                .ThenBy(t => t.StartTime)
                .ToList();
            var now = DateTime.Now;
            var nextRow = orderedRows
                .OrderBy(t => GetNextOccurrenceDateTime(t.DayOfWeek, t.StartTime, now))
                .FirstOrDefault();
            var firstRow = orderedRows.FirstOrDefault();
            var dayOfWeek = nextRow?.DayOfWeek ?? firstRow?.DayOfWeek ?? string.Empty;
            var startTime = nextRow?.StartTime ?? firstRow?.StartTime ?? TimeOnly.MinValue;
            var endTime = nextRow?.EndTime ?? firstRow?.EndTime ?? TimeOnly.MinValue;
            var dayText = BuildCompactDayText(orderedRows.Select(t => t.DayOfWeek).ToList());
            var timeText = BuildGroupedTimeText(orderedRows);
            var scheduleText = BuildGroupedScheduleText(groupName, dayText, timeText);
            var isFull = registeredStudentCount >= maxStudents;
            var isRegistered = isOfficialRegistration || isTemporarySelection;

            return new StudentCourseScheduleResponse
            {
                Id = scheduleGroupId,
                CourseId = courseId,
                DayOfWeek = dayOfWeek,
                DayText = dayText,
                TimeText = timeText,
                ScheduleText = scheduleText,
                TeacherName = teacherName,
                NextOccurrenceText = nextRow == null ? "Chưa cập nhật" : GetNextOccurrenceText(dayOfWeek, startTime),
                StartTime = startTime,
                EndTime = endTime,
                MinStudents = minStudents,
                MaxStudents = maxStudents,
                RegisteredStudentCount = registeredStudentCount,
                RemainingSlots = Math.Max(0, maxStudents - registeredStudentCount),
                IsFull = isFull,
                IsRegistered = isRegistered,
                IsTemporarySelection = isTemporarySelection,
                CanCancelSelection = isTemporarySelection && isRegistrationOpen,
                RegistrationStatusText = isRegistered
                    ? "Đã chọn lịch"
                    : isFull
                        ? "Đã đủ chỗ"
                        : "Có thể tham gia",
                RegistrationStatusClass = isRegistered
                    ? "border-emerald-100 bg-emerald-50 text-emerald-700"
                    : isFull
                        ? "border-rose-100 bg-rose-50 text-rose-700"
                        : "border-blue-100 bg-blue-50 text-blue-700"
            };
        }

        private static string BuildGroupedScheduleText(string groupName, string dayText, string timeText)
        {
            var patternText = string.IsNullOrWhiteSpace(dayText) || dayText == "Chưa cập nhật"
                ? timeText
                : dayText + ", " + timeText;

            if (string.IsNullOrWhiteSpace(groupName))
            {
                return patternText;
            }

            if (string.IsNullOrWhiteSpace(patternText) || patternText == "Chưa cập nhật")
            {
                return groupName;
            }

            return groupName + " - " + patternText;
        }

        private static string BuildGroupedTimeText(List<CourseSchedules> rows)
        {
            if (rows.Count == 0)
            {
                return "Chưa cập nhật";
            }

            var ranges = rows
                .GroupBy(t => new { t.StartTime, t.EndTime })
                .Select(t => new
                {
                    t.Key.StartTime,
                    t.Key.EndTime,
                    FirstDayOrder = t.Min(x => GetDayOrder(x.DayOfWeek))
                })
                .OrderBy(t => t.FirstDayOrder)
                .ThenBy(t => t.StartTime)
                .ToList();

            if (ranges.Count == 1)
            {
                return FormatTimeRange(ranges[0].StartTime, ranges[0].EndTime);
            }

            return string.Join("; ", rows
                .OrderBy(t => GetDayOrder(t.DayOfWeek))
                .ThenBy(t => t.StartTime)
                .Select(t => TranslateDayOfWeek(t.DayOfWeek) + " " + FormatTimeRange(t.StartTime, t.EndTime))
                .Distinct());
        }

        private static string BuildCompactDayText(List<string> days)
        {
            var orderedDays = days
                .Select(NormalizeDayOfWeek)
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Distinct()
                .OrderBy(GetDayOrder)
                .ToList();

            if (orderedDays.Count == 0)
            {
                return "Chưa cập nhật";
            }

            if (orderedDays.Count == 1)
            {
                return TranslateDayOfWeek(orderedDays[0]);
            }

            var weekdayNumbers = orderedDays
                .Where(t => t != "Sunday")
                .Select(GetShortDayNumber)
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .ToList();
            var hasSunday = orderedDays.Contains("Sunday");
            var parts = new List<string>();

            if (weekdayNumbers.Count > 0)
            {
                parts.Add("Thứ " + CollapseDayNumbers(weekdayNumbers));
            }

            if (hasSunday)
            {
                parts.Add("Chủ nhật");
            }

            return string.Join(", ", parts);
        }

        private static string CollapseDayNumbers(List<string> dayNumbers)
        {
            var numbers = dayNumbers
                .Select(t => int.TryParse(t, out var value) ? value : 0)
                .Where(t => t > 0)
                .ToList();

            if (numbers.Count >= 3 && numbers.Zip(numbers.Skip(1), (left, right) => right - left).All(t => t == 1))
            {
                return numbers.First() + "-" + numbers.Last();
            }

            return string.Join("-", dayNumbers);
        }

        private static string GetShortDayNumber(string dayOfWeek)
        {
            return NormalizeDayOfWeek(dayOfWeek) switch
            {
                "Monday" => "2",
                "Tuesday" => "3",
                "Wednesday" => "4",
                "Thursday" => "5",
                "Friday" => "6",
                "Saturday" => "7",
                _ => string.Empty
            };
        }

        private static string FormatTimeRange(TimeOnly startTime, TimeOnly endTime)
        {
            return startTime.ToString("HH:mm") + " - " + endTime.ToString("HH:mm");
        }

        private static StudentCourseScheduleResponse? GetNearestSchedule(List<StudentCourseScheduleResponse> schedules)
        {
            if (schedules.Count == 0)
            {
                return null;
            }

            var now = DateTime.Now;
            return schedules
                .Where(t => !string.IsNullOrWhiteSpace(NormalizeDayOfWeek(t.DayOfWeek)))
                .OrderBy(t => GetNextOccurrenceDateTime(t.DayOfWeek, t.StartTime, now))
                .FirstOrDefault()
                ?? schedules.FirstOrDefault();
        }

        private static string GetCourseStatusText(string status)
        {
            if (IsOpenRegistrationStatus(status))
            {
                return "Đang tuyển sinh";
            }

            return status switch
            {
                CourseStatusClosedRegistration => "Đã hết hạn đăng ký",
                "Closed" => "Đã đóng",
                _ => string.IsNullOrWhiteSpace(status) ? "Chưa cập nhật" : status
            };
        }

        private static string GetCourseStatusClass(string status)
        {
            if (IsOpenRegistrationStatus(status))
            {
                return "border-emerald-100 bg-emerald-50 text-emerald-700";
            }

            return status switch
            {
                CourseStatusClosedRegistration => "border-slate-200 bg-slate-100 text-slate-600",
                "Closed" => "border-slate-200 bg-slate-100 text-slate-600",
                _ => "border-blue-100 bg-blue-50 text-blue-700"
            };
        }

        private static bool IsOpenRegistrationStatus(string? status)
        {
            return status == CourseStatusOpenRegistration || status == CourseStatusOpenRegistion;
        }

        private static int GetDayOrder(string dayOfWeek)
        {
            return NormalizeDayOfWeek(dayOfWeek) switch
            {
                "Monday" => 1,
                "Tuesday" => 2,
                "Wednesday" => 3,
                "Thursday" => 4,
                "Friday" => 5,
                "Saturday" => 6,
                "Sunday" => 7,
                _ => 99
            };
        }

        private static string TranslateDayOfWeek(string dayOfWeek)
        {
            return NormalizeDayOfWeek(dayOfWeek) switch
            {
                "Monday" => "Thứ 2",
                "Tuesday" => "Thứ 3",
                "Wednesday" => "Thứ 4",
                "Thursday" => "Thứ 5",
                "Friday" => "Thứ 6",
                "Saturday" => "Thứ 7",
                "Sunday" => "Chủ nhật",
                _ => string.IsNullOrWhiteSpace(dayOfWeek) ? "Chưa cập nhật" : dayOfWeek
            };
        }

        private static string NormalizeDayOfWeek(string? dayOfWeek)
        {
            return (dayOfWeek ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "monday" or "thứ 2" or "thu 2" => "Monday",
                "tuesday" or "thứ 3" or "thu 3" => "Tuesday",
                "wednesday" or "thứ 4" or "thu 4" => "Wednesday",
                "thursday" or "thứ 5" or "thu 5" => "Thursday",
                "friday" or "thứ 6" or "thu 6" => "Friday",
                "saturday" or "thứ 7" or "thu 7" => "Saturday",
                "sunday" or "chủ nhật" or "chu nhat" => "Sunday",
                _ => string.Empty
            };
        }

        private static string GetNextOccurrenceText(string dayOfWeek, TimeOnly startTime)
        {
            var nextOccurrence = GetNextOccurrenceDateTime(dayOfWeek, startTime, DateTime.Now);
            return nextOccurrence.ToString("dd/MM/yyyy HH:mm");
        }

        private static DateTime GetNextOccurrenceDateTime(string dayOfWeek, TimeOnly startTime, DateTime now)
        {
            var targetDay = NormalizeDayOfWeek(dayOfWeek) switch
            {
                "Monday" => DayOfWeek.Monday,
                "Tuesday" => DayOfWeek.Tuesday,
                "Wednesday" => DayOfWeek.Wednesday,
                "Thursday" => DayOfWeek.Thursday,
                "Friday" => DayOfWeek.Friday,
                "Saturday" => DayOfWeek.Saturday,
                "Sunday" => DayOfWeek.Sunday,
                _ => now.DayOfWeek
            };

            var daysUntil = ((int)targetDay - (int)now.DayOfWeek + 7) % 7;
            var nextDate = now.Date.AddDays(daysUntil);
            var nextDateTime = nextDate.Add(startTime.ToTimeSpan());

            if (nextDateTime <= now)
            {
                nextDateTime = nextDateTime.AddDays(7);
            }

            return nextDateTime;
        }

        private class StudentSessionResult
        {
            public bool IsValid { get; set; }
            public long UserId { get; set; }
        }
    }
}
