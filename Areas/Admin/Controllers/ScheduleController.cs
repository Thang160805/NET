using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Admin.Models.Course;
using TTTA.Areas.Admin.Models.Schedule;
using TTTA.Models;

namespace TTTA.Areas.Admin.Controllers
{
    [Area("Admin")]
    public class ScheduleController : Controller
    {
        private readonly DataContext _context;

        public ScheduleController(DataContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> Index(long? courseId, long? scheduleId)
        {
            if (!IsAdmin())
            {
                return RedirectToAction("Index", "Login");
            }

            var courseOptions = await GetCourseOptionsAsync();
            var selectedCourseId = courseId ?? courseOptions.FirstOrDefault()?.Id;
            var scheduleGroups = await GetScheduleGroupItemsAsync(selectedCourseId);
            var selectedScheduleGroup = ResolveSelectedScheduleGroup(scheduleGroups, scheduleId);

            ViewBag.ScheduleGroups = scheduleGroups;
            ViewBag.SelectedScheduleGroup = selectedScheduleGroup;

            var model = new ScheduleIndexViewModel
            {
                CourseOptions = courseOptions,
                SelectedCourseId = selectedCourseId,
                SelectedCourse = courseOptions.FirstOrDefault(t => t.Id == selectedCourseId),
                SelectedScheduleId = selectedScheduleGroup?.GroupId
            };

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Create(long? courseId)
        {
            if (!IsAdmin())
            {
                return RedirectToAction("Index", "Login");
            }

            var model = await BuildScheduleFormViewModelAsync(courseId);
            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(long? courseId, long? id)
        {
            if (!IsAdmin())
            {
                return RedirectToAction("Index", "Login");
            }

            var model = await BuildScheduleFormViewModelAsync(courseId, id);
            if (model.SelectedCourse != null && !((ViewBag.ScheduleGroups as List<AdminScheduleGroupItem>)?.Any() ?? false))
            {
                TempData["ToastMessage"] = "Khóa học này chưa có lịch cụm để chỉnh sửa.";
                TempData["ToastType"] = "error";
            }

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Details(long? courseId, long? id)
        {
            if (!IsAdmin())
            {
                return RedirectToAction("Index", "Login");
            }

            var courseOptions = await GetCourseOptionsAsync();
            var selectedCourseId = courseId ?? courseOptions.FirstOrDefault()?.Id;
            var scheduleGroups = await GetScheduleGroupItemsAsync(selectedCourseId);
            var selectedScheduleGroup = ResolveSelectedScheduleGroup(scheduleGroups, id);

            ViewBag.ScheduleGroups = scheduleGroups;
            ViewBag.SelectedScheduleGroup = selectedScheduleGroup;

            var model = new ScheduleDetailsViewModel
            {
                CourseOptions = courseOptions,
                SelectedCourseId = selectedCourseId,
                SelectedCourse = courseOptions.FirstOrDefault(t => t.Id == selectedCourseId),
                SelectedScheduleId = selectedScheduleGroup?.GroupId
            };

            if (model.SelectedCourse != null && !scheduleGroups.Any())
            {
                TempData["ToastMessage"] = "Khóa học này chưa có lịch cụm để xem chi tiết.";
                TempData["ToastType"] = "error";
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveCourseSchedule(long? scheduleId, CourseScheduleRequest request)
        {
            if (!IsAdmin())
            {
                return RedirectToAction("Index", "Login");
            }

            if (request.CourseId <= 0)
            {
                TempData["ToastMessage"] = "Vui lòng chọn khóa học để lưu lịch học.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Create));
            }

            var course = await _context.Courses
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == request.CourseId);

            if (course == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy khóa học để lưu lịch học.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index));
            }

            var selectedDays = GetSelectedDaysFromForm();
            if (!selectedDays.Any())
            {
                TempData["ToastMessage"] = "Vui lòng chọn ít nhất một thứ học cho lịch cụm.";
                TempData["ToastType"] = "error";
                return RedirectToForm(scheduleId, request.CourseId);
            }

            if (request.StartTime >= request.EndTime)
            {
                TempData["ToastMessage"] = "Giờ kết thúc phải lớn hơn giờ bắt đầu.";
                TempData["ToastType"] = "error";
                return RedirectToForm(scheduleId, request.CourseId);
            }

            if (!request.TeacherId.HasValue || request.TeacherId.Value <= 0)
            {
                TempData["ToastMessage"] = "Vui lòng chọn giáo viên phụ trách lịch này.";
                TempData["ToastType"] = "error";
                return RedirectToForm(scheduleId, request.CourseId);
            }

            var teacher = await _context.Teachers
                .AsNoTracking()
                .Include(t => t.User)
                .FirstOrDefaultAsync(t => t.Id == request.TeacherId.Value && t.Status == "Active");

            if (teacher == null)
            {
                TempData["ToastMessage"] = "Giáo viên đã chọn không hợp lệ hoặc không đang hoạt động.";
                TempData["ToastType"] = "error";
                return RedirectToForm(scheduleId, request.CourseId);
            }

            var scheduleGroups = await _context.Set<CourseScheduleGroups>()
                .AsNoTracking()
                .Where(t => t.CourseId == request.CourseId)
                .OrderBy(t => t.Id)
                .ToListAsync();

            var conflictRow = await FindTeacherClassScheduleConflictAsync(
                request.TeacherId.Value,
                selectedDays,
                request.StartTime,
                request.EndTime,
                scheduleId);

            if (conflictRow != null)
            {
                TempData["ToastMessage"] = $"Giáo viên {teacher.User.FullName} đã có {conflictRow.ConflictName} trùng {ScheduleUiHelper.GetDayLabel(conflictRow.DayOfWeek)} {conflictRow.StartTime:HH\\:mm}-{conflictRow.EndTime:HH\\:mm}.";
                TempData["ToastType"] = "error";
                return RedirectToForm(scheduleId, request.CourseId);
            }

            var groupName = (Request.Form["GroupName"].ToString() ?? string.Empty).Trim();
            CourseScheduleGroups? scheduleGroup;

            if (scheduleId.HasValue)
            {
                scheduleGroup = await _context.Set<CourseScheduleGroups>()
                    .FirstOrDefaultAsync(t => t.Id == scheduleId.Value && t.CourseId == request.CourseId);

                if (scheduleGroup == null)
                {
                    TempData["ToastMessage"] = "Không tìm thấy lịch cụm cần chỉnh sửa.";
                    TempData["ToastType"] = "error";
                    return RedirectToAction(nameof(Index), new { courseId = request.CourseId });
                }

                if (string.IsNullOrWhiteSpace(groupName))
                {
                    groupName = scheduleGroup.GroupName;
                }

                scheduleGroup.GroupName = string.IsNullOrWhiteSpace(groupName)
                    ? $"Lich {scheduleGroup.Id}"
                    : groupName;
                scheduleGroup.TeacherId = request.TeacherId.Value;

                var currentRows = await _context.CourseSchedules
                    .Where(t => t.ScheduleGroupId == scheduleGroup.Id)
                    .ToListAsync();

                var currentRowLookup = currentRows
                    .GroupBy(t => ScheduleUiHelper.NormalizeDayOfWeek(t.DayOfWeek))
                    .ToDictionary(t => t.Key, t => t.First());

                foreach (var row in currentRows)
                {
                    var normalizedDay = ScheduleUiHelper.NormalizeDayOfWeek(row.DayOfWeek);
                    if (!selectedDays.Contains(normalizedDay))
                    {
                        _context.CourseSchedules.Remove(row);
                    }
                }

                foreach (var day in selectedDays)
                {
                    if (currentRowLookup.TryGetValue(day, out var row))
                    {
                        row.DayOfWeek = day;
                        row.StartTime = request.StartTime;
                        row.EndTime = request.EndTime;
                        row.UpdatedAt = DateTime.Now;
                    }
                    else
                    {
                        _context.CourseSchedules.Add(new CourseSchedules
                        {
                            ScheduleGroupId = scheduleGroup.Id,
                            DayOfWeek = day,
                            StartTime = request.StartTime,
                            EndTime = request.EndTime,
                            CreatedAt = DateTime.Now,
                            UpdatedAt = DateTime.Now
                        });
                    }
                }

                TempData["ToastMessage"] = "Cập nhật lịch cụm thành công.";
                TempData["ToastType"] = "success";
            }
            else
            {
                var nextGroupNumber = scheduleGroups.Count + 1;
                scheduleGroup = new CourseScheduleGroups
                {
                    CourseId = request.CourseId,
                    TeacherId = request.TeacherId.Value,
                    GroupName = string.IsNullOrWhiteSpace(groupName) ? $"Lịch {nextGroupNumber}" : groupName,
                    CreatedAt = DateTime.Now
                };

                _context.Set<CourseScheduleGroups>().Add(scheduleGroup);
                await _context.SaveChangesAsync();

                foreach (var day in selectedDays)
                {
                    _context.CourseSchedules.Add(new CourseSchedules
                    {
                        ScheduleGroupId = scheduleGroup.Id,
                        DayOfWeek = day,
                        StartTime = request.StartTime,
                        EndTime = request.EndTime,
                        CreatedAt = DateTime.Now,
                        UpdatedAt = DateTime.Now
                    });
                }

                TempData["ToastMessage"] = "Thêm lịch cụm thành công.";
                TempData["ToastType"] = "success";
            }

            await _context.SaveChangesAsync();
            await SyncTeacherAssignmentsForScheduleGroupAsync(scheduleGroup!.Id, DateTime.Now);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Details), new
            {
                courseId = request.CourseId,
                id = scheduleGroup!.Id
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCourseSchedule(long id, long courseId)
        {
            if (!IsAdmin())
            {
                return RedirectToAction("Index", "Login");
            }

            var scheduleGroup = await _context.CourseScheduleGroups
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == id && t.CourseId == courseId);

            if (scheduleGroup == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy lịch cụm để xóa.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index), new { courseId });
            }

            var classRows = await _context.Classes
                .AsNoTracking()
                .Where(t => t.ScheduleGroupId == id)
                .Join(
                    _context.Courses.AsNoTracking(),
                    classes => classes.CourseId,
                    course => course.Id,
                    (classes, course) => new ScheduleDeleteClassRow
                    {
                        ClassId = classes.Id,
                        ClassName = classes.ClassName,
                        Duration = course.Duration
                    })
                .ToListAsync();

            if (classRows.Count > 0)
            {
                var incompleteClass = await FindIncompleteClassForScheduleDeleteAsync(classRows);
                if (incompleteClass != null)
                {
                    TempData["ToastMessage"] = $"Lịch này đang được lớp {incompleteClass.ClassName} sử dụng. Lớp mới dạy {incompleteClass.CompletedSessionCount}/{incompleteClass.RequiredSessionCount} buổi, cần dạy hết các buổi mới được xóa lịch.";
                    TempData["ToastType"] = "error";
                    return RedirectToAction(nameof(Details), new { courseId, id });
                }

                using var completedTransaction = await _context.Database.BeginTransactionAsync();
                var now = DateTime.Now;
                var classIds = classRows.Select(t => t.ClassId).ToList();
                var completedClasses = await _context.Classes
                    .Where(t => classIds.Contains(t.Id) && t.Status != "Completed")
                    .ToListAsync();

                foreach (var item in completedClasses)
                {
                    item.Status = "Completed";
                    item.UpdatedAt = now;
                }

                await _context.CourseRegistrations
                    .Where(t => t.CourseScheduleGroupId == id)
                    .ExecuteDeleteAsync();

                await _context.CourseSchedules
                    .Where(t => t.ScheduleGroupId == id)
                    .ExecuteDeleteAsync();

                await _context.SaveChangesAsync();
                await completedTransaction.CommitAsync();

                TempData["ToastMessage"] = "Lớp đã dạy đủ buổi. Đã xóa lịch khỏi danh sách quản lý và chuyển lớp sang trạng thái hoàn thành.";
                TempData["ToastType"] = "success";
                return RedirectToAction(nameof(Index), new { courseId });
            }

            using var transaction = await _context.Database.BeginTransactionAsync();

            await _context.CourseRegistrations
                .Where(t => t.CourseScheduleGroupId == id)
                .ExecuteDeleteAsync();

            await _context.CourseSchedules
                .Where(t => t.ScheduleGroupId == id)
                .ExecuteDeleteAsync();

            var deletedGroupCount = await _context.CourseScheduleGroups
                .Where(t => t.Id == id && t.CourseId == courseId)
                .ExecuteDeleteAsync();

            await transaction.CommitAsync();

            if (deletedGroupCount == 0)
            {
                TempData["ToastMessage"] = "Lịch cụm này đã được xóa trước đó.";
                TempData["ToastType"] = "info";
                return RedirectToAction(nameof(Index), new { courseId });
            }

            TempData["ToastMessage"] = "Xóa lịch cụm thành công.";
            TempData["ToastType"] = "success";
            return RedirectToAction(nameof(Index), new { courseId });
        }

        private async Task<ScheduleDeleteBlockRow?> FindIncompleteClassForScheduleDeleteAsync(List<ScheduleDeleteClassRow> classRows)
        {
            var classIds = classRows
                .Select(t => t.ClassId)
                .Distinct()
                .ToList();

            if (classIds.Count == 0)
            {
                return null;
            }

            var sessionRows = await _context.ClassSessions
                .AsNoTracking()
                .Where(t => t.ClassId.HasValue && classIds.Contains(t.ClassId.Value))
                .Select(t => new
                {
                    t.Id,
                    ClassId = t.ClassId!.Value,
                    t.SessionNumber,
                    t.IsAttendanceTaken
                })
                .ToListAsync();

            var sessionIds = sessionRows
                .Select(t => t.Id)
                .Distinct()
                .ToList();

            var completedTeacherSessionIds = sessionIds.Count == 0
                ? new HashSet<long>()
                : (await _context.TeacherAttendances
                    .AsNoTracking()
                    .Where(t => sessionIds.Contains(t.ClassSessionId) && t.Status == "Completed")
                    .Select(t => t.ClassSessionId)
                    .Distinct()
                    .ToListAsync())
                    .ToHashSet();

            var completedSessionLookup = sessionRows
                .Where(t => t.IsAttendanceTaken || completedTeacherSessionIds.Contains(t.Id))
                .GroupBy(t => t.ClassId)
                .ToDictionary(
                    t => t.Key,
                    t => t.Select(x => x.SessionNumber).Distinct().Count());

            foreach (var classRow in classRows)
            {
                var requiredSessionCount = Math.Max(classRow.Duration, 0);
                var completedSessionCount = completedSessionLookup.GetValueOrDefault(classRow.ClassId);

                if (completedSessionCount < requiredSessionCount)
                {
                    return new ScheduleDeleteBlockRow
                    {
                        ClassName = classRow.ClassName,
                        RequiredSessionCount = requiredSessionCount,
                        CompletedSessionCount = completedSessionCount
                    };
                }
            }

            return null;
        }

        private bool IsAdmin()
        {
            return HttpContext.Session.GetString("AdminRole") == "Admin";
        }

        private async Task<List<CourseResponse>> GetCourseOptionsAsync()
        {
            return await _context.Courses
                .AsNoTracking()
                .Select(t => new CourseResponse
                {
                    Id = t.Id,
                    CourseCode = t.CourseCode,
                    CourseName = t.CourseName,
                    Level = t.Level,
                    Duration = t.Duration,
                    Price = t.Price,
                    Status = t.Status
                })
                .OrderBy(t => t.CourseName)
                .ToListAsync();
        }

        private async Task<List<ScheduleTeacherResponse>> GetTeacherOptionsAsync()
        {
            return await _context.Teachers
                .AsNoTracking()
                .Include(t => t.User)
                .Where(t => t.Status == "Active")
                .OrderBy(t => t.User.FullName)
                .Select(t => new ScheduleTeacherResponse
                {
                    TeacherId = t.Id,
                    TeacherName = t.User.FullName,
                    Specialization = t.Specialization ?? ""
                })
                .ToListAsync();
        }

        private async Task<List<AdminScheduleGroupItem>> GetScheduleGroupItemsAsync(long? courseId)
        {
            if (!courseId.HasValue)
            {
                return new List<AdminScheduleGroupItem>();
            }

            var groups = await _context.CourseScheduleGroups
                .AsNoTracking()
                .Where(t => t.CourseId == courseId.Value)
                .OrderBy(t => t.Id)
                .ToListAsync();

            if (!groups.Any())
            {
                return new List<AdminScheduleGroupItem>();
            }

            var groupIds = groups.Select(t => t.Id).ToList();
            var teacherIds = groups
                .Where(t => t.TeacherId.HasValue)
                .Select(t => t.TeacherId!.Value)
                .Distinct()
                .ToList();

            var scheduleRows = await _context.CourseSchedules
                .AsNoTracking()
                .Where(t => groupIds.Contains(t.ScheduleGroupId))
                .ToListAsync();

            var visibleGroupIds = scheduleRows
                .Select(t => t.ScheduleGroupId)
                .Distinct()
                .ToHashSet();

            groups = groups
                .Where(t => visibleGroupIds.Contains(t.Id))
                .ToList();

            if (!groups.Any())
            {
                return new List<AdminScheduleGroupItem>();
            }

            groupIds = groups.Select(t => t.Id).ToList();
            teacherIds = groups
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

            var classCountLookup = await _context.Classes
                .AsNoTracking()
                .Where(t => groupIds.Contains(t.ScheduleGroupId))
                .GroupBy(t => t.ScheduleGroupId)
                .Select(t => new
                {
                    ScheduleGroupId = t.Key,
                    Count = t.Select(x => x.Id).Distinct().Count()
                })
                .ToDictionaryAsync(t => t.ScheduleGroupId, t => t.Count);

            var registrationCountLookup = await _context.CourseRegistrations
                .AsNoTracking()
                .Where(t => groupIds.Contains(t.CourseScheduleGroupId) &&
                            t.Status != "Cancelled" &&
                            t.Status != "Rejected")
                .GroupBy(t => t.CourseScheduleGroupId)
                .Select(t => new
                {
                    ScheduleGroupId = t.Key,
                    Count = t.Select(x => x.StudentId).Distinct().Count()
                })
                .ToDictionaryAsync(t => t.ScheduleGroupId, t => t.Count);

            var items = new List<AdminScheduleGroupItem>();

            for (var index = 0; index < groups.Count; index++)
            {
                var group = groups[index];
                var rows = scheduleRows
                    .Where(t => t.ScheduleGroupId == group.Id)
                    .OrderBy(t => ScheduleUiHelper.GetDayOrder(t.DayOfWeek))
                    .ThenBy(t => t.StartTime)
                    .ToList();

                var days = rows
                    .Select(t => new AdminScheduleGroupDayItem
                    {
                        NormalizedDayOfWeek = ScheduleUiHelper.NormalizeDayOfWeek(t.DayOfWeek),
                        DayLabel = ScheduleUiHelper.GetDayLabel(t.DayOfWeek),
                        DayOrder = ScheduleUiHelper.GetDayOrder(t.DayOfWeek)
                    })
                    .ToList();

                var startTime = rows.FirstOrDefault()?.StartTime ?? new TimeOnly(18, 0);
                var endTime = rows.FirstOrDefault()?.EndTime ?? new TimeOnly(20, 0);
                var updatedAt = rows
                    .Select(t => t.UpdatedAt ?? t.CreatedAt)
                    .Where(t => t.HasValue)
                    .OrderByDescending(t => t)
                    .FirstOrDefault()
                    ?? group.CreatedAt;

                var compactDaysText = BuildCompactDayText(days.Select(t => t.NormalizedDayOfWeek).ToList());
                var timeText = $"{startTime:HH\\:mm} - {endTime:HH\\:mm}";

                items.Add(new AdminScheduleGroupItem
                {
                    GroupId = group.Id,
                    CourseId = group.CourseId,
                    TeacherId = group.TeacherId,
                    TeacherName = group.TeacherId.HasValue
                        ? teacherLookup.GetValueOrDefault(group.TeacherId.Value, "ChÆ°a cáº­p nháº­t")
                        : "ChÆ°a phÃ¢n cÃ´ng",
                    GroupName = string.IsNullOrWhiteSpace(group.GroupName) ? $"Lịch {index + 1}" : group.GroupName,
                    CompactDaysText = compactDaysText,
                    DaysText = string.Join(", ", days.Select(t => t.DayLabel)),
                    PatternText = string.IsNullOrWhiteSpace(compactDaysText) ? timeText : $"{compactDaysText}, {timeText}",
                    TimeText = timeText,
                    StartTime = startTime,
                    EndTime = endTime,
                    UpdatedAt = updatedAt,
                    DayCount = days.Count,
                    ClassCount = classCountLookup.GetValueOrDefault(group.Id),
                    RegistrationCount = registrationCountLookup.GetValueOrDefault(group.Id),
                    Days = days
                });
            }

            return items
                .OrderBy(t => t.Days.FirstOrDefault()?.DayOrder ?? 99)
                .ThenBy(t => t.StartTime)
                .ThenBy(t => t.GroupId)
                .ToList();
        }

        private async Task<ScheduleFormViewModel> BuildScheduleFormViewModelAsync(long? courseId, long? scheduleId = null)
        {
            var courseOptions = await GetCourseOptionsAsync();
            var selectedCourseId = courseId ?? courseOptions.FirstOrDefault()?.Id;
            var selectedCourse = courseOptions.FirstOrDefault(t => t.Id == selectedCourseId);
            var scheduleGroups = await GetScheduleGroupItemsAsync(selectedCourseId);
            var selectedScheduleGroup = ResolveSelectedScheduleGroup(scheduleGroups, scheduleId);
            var teacherOptions = await GetTeacherOptionsAsync();
            var selectedTeacherId = selectedScheduleGroup?.TeacherId ?? teacherOptions.FirstOrDefault()?.TeacherId;
            var selectedTeacherName = selectedTeacherId.HasValue
                ? teacherOptions.FirstOrDefault(t => t.TeacherId == selectedTeacherId.Value)?.TeacherName ?? string.Empty
                : string.Empty;

            ViewBag.ScheduleGroups = scheduleGroups;
            ViewBag.FormState = new AdminScheduleFormState
            {
                GroupId = selectedScheduleGroup?.GroupId,
                GroupName = selectedScheduleGroup?.GroupName ?? string.Empty,
                TeacherId = selectedTeacherId,
                TeacherName = selectedTeacherName,
                SelectedDays = selectedScheduleGroup?.Days.Select(t => t.NormalizedDayOfWeek).ToList()
                    ?? new List<string> { "Monday", "Wednesday", "Friday" },
                StartTime = selectedScheduleGroup?.StartTime ?? new TimeOnly(18, 0),
                EndTime = selectedScheduleGroup?.EndTime ?? new TimeOnly(20, 0),
                ExistingGroupCount = scheduleGroups.Count
            };

            return new ScheduleFormViewModel
            {
                ScheduleId = selectedScheduleGroup?.GroupId,
                SelectedCourseId = selectedCourseId,
                SelectedCourse = selectedCourse,
                CourseOptions = courseOptions,
                TeacherOptions = teacherOptions,
                Request = new CourseScheduleRequest
                {
                    CourseId = selectedCourseId ?? 0,
                    TeacherId = selectedTeacherId,
                    StartTime = selectedScheduleGroup?.StartTime ?? new TimeOnly(18, 0),
                    EndTime = selectedScheduleGroup?.EndTime ?? new TimeOnly(20, 0)
                }
            };
        }

        private static AdminScheduleGroupItem? ResolveSelectedScheduleGroup(List<AdminScheduleGroupItem> groups, long? scheduleId)
        {
            if (!groups.Any())
            {
                return null;
            }

            return groups.FirstOrDefault(t => t.GroupId == scheduleId) ?? groups.First();
        }

        private List<string> GetSelectedDaysFromForm()
        {
            return Request.Form["SelectedDays"]
                .ToArray()
                .Select(ScheduleUiHelper.NormalizeDayOfWeek)
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Distinct()
                .OrderBy(t => ScheduleUiHelper.GetDayOrder(t))
                .ToList();
        }

        private static string BuildCompactDayText(List<string> normalizedDays)
        {
            var orderedTokens = normalizedDays
                .OrderBy(t => ScheduleUiHelper.GetDayOrder(t))
                .Select(t => t switch
                {
                    "Monday" => "2",
                    "Tuesday" => "3",
                    "Wednesday" => "4",
                    "Thursday" => "5",
                    "Friday" => "6",
                    "Saturday" => "7",
                    "Sunday" => "CN",
                    _ => string.Empty
                })
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .ToList();

            if (!orderedTokens.Any())
            {
                return string.Empty;
            }

            if (orderedTokens.Count == 1 && orderedTokens[0] == "CN")
            {
                return "Chủ nhật";
            }

            if (orderedTokens.All(t => t != "CN"))
            {
                return "Thứ " + string.Join("-", orderedTokens);
            }

            return string.Join("-", orderedTokens);
        }

        private async Task<TeacherScheduleConflictRow?> FindTeacherClassScheduleConflictAsync(
            long teacherId,
            List<string> selectedDays,
            TimeOnly startTime,
            TimeOnly endTime,
            long? excludeScheduleGroupId = null,
            long? excludeClassId = null)
        {
            var existingScheduleRows = await _context.CourseScheduleGroups
                .AsNoTracking()
                .Where(group => group.TeacherId == teacherId &&
                                (!excludeScheduleGroupId.HasValue || group.Id != excludeScheduleGroupId.Value))
                .Join(
                    _context.CourseSchedules.AsNoTracking(),
                    group => group.Id,
                    courseSchedule => courseSchedule.ScheduleGroupId,
                    (group, courseSchedule) => new TeacherScheduleConflictRow
                    {
                        ClassId = 0,
                        ClassName = string.Empty,
                        ConflictName = "lịch " + (string.IsNullOrWhiteSpace(group.GroupName) ? ("#" + group.Id) : group.GroupName),
                        ScheduleGroupId = group.Id,
                        DayOfWeek = courseSchedule.DayOfWeek,
                        StartTime = courseSchedule.StartTime,
                        EndTime = courseSchedule.EndTime
                    })
                .ToListAsync();

            var scheduleConflict = existingScheduleRows
                .GroupBy(t => new { t.ScheduleGroupId, t.DayOfWeek, t.StartTime, t.EndTime })
                .Select(t => t.First())
                .FirstOrDefault(t =>
                    selectedDays.Contains(ScheduleUiHelper.NormalizeDayOfWeek(t.DayOfWeek)) &&
                    startTime < t.EndTime &&
                    endTime > t.StartTime);

            if (scheduleConflict != null)
            {
                return scheduleConflict;
            }

            var existingRows = await _context.Classes
                .AsNoTracking()
                .Where(classes => classes.TeacherId == teacherId &&
                                  (!excludeClassId.HasValue || classes.Id != excludeClassId.Value) &&
                                  classes.Status != "Completed" &&
                                  classes.Status != "Cancelled")
                .Join(
                    _context.CourseSchedules.AsNoTracking(),
                    classes => classes.ScheduleGroupId,
                    courseSchedule => courseSchedule.ScheduleGroupId,
                    (classes, courseSchedule) => new TeacherScheduleConflictRow
                    {
                        ClassId = classes.Id,
                        ClassName = classes.ClassName,
                        ConflictName = "lớp " + classes.ClassName,
                        ScheduleGroupId = classes.ScheduleGroupId,
                        DayOfWeek = courseSchedule.DayOfWeek,
                        StartTime = courseSchedule.StartTime,
                        EndTime = courseSchedule.EndTime
                    })
                .ToListAsync();

            return existingRows
                .Where(t => !excludeScheduleGroupId.HasValue || t.ScheduleGroupId != excludeScheduleGroupId.Value)
                .GroupBy(t => new { t.ClassId, t.ScheduleGroupId, t.DayOfWeek, t.StartTime, t.EndTime })
                .Select(t => t.First())
                .FirstOrDefault(t =>
                    selectedDays.Contains(ScheduleUiHelper.NormalizeDayOfWeek(t.DayOfWeek)) &&
                    startTime < t.EndTime &&
                    endTime > t.StartTime);
        }

        private async Task SyncTeacherAssignmentsForScheduleGroupAsync(long scheduleGroupId, DateTime now)
        {
            var scheduleGroup = await _context.CourseScheduleGroups
                .AsNoTracking()
                .FirstOrDefaultAsync(sg => sg.Id == scheduleGroupId && sg.TeacherId.HasValue);

            if (scheduleGroup == null || !scheduleGroup.TeacherId.HasValue)
            {
                return;
            }

            var teacherId = scheduleGroup.TeacherId.Value;
            var classes = await _context.Classes
                .Where(c => c.ScheduleGroupId == scheduleGroupId)
                .ToListAsync();

            foreach (var item in classes)
            {
                item.TeacherId = teacherId;
                item.ScheduleGroupId = scheduleGroupId;
                item.UpdatedAt = now;
            }
        }

        private IActionResult RedirectToForm(long? scheduleId, long courseId)
        {
            return scheduleId.HasValue
                ? RedirectToAction(nameof(Edit), new { courseId, id = scheduleId.Value })
                : RedirectToAction(nameof(Create), new { courseId });
        }

        private sealed class TeacherScheduleConflictRow
        {
            public long ClassId { get; set; }
            public string ClassName { get; set; } = "";
            public string ConflictName { get; set; } = "";
            public long ScheduleGroupId { get; set; }
            public string DayOfWeek { get; set; } = "";
            public TimeOnly StartTime { get; set; }
            public TimeOnly EndTime { get; set; }
        }

        private sealed class ScheduleDeleteClassRow
        {
            public long ClassId { get; set; }
            public string ClassName { get; set; } = "";
            public int Duration { get; set; }
        }

        private sealed class ScheduleDeleteBlockRow
        {
            public string ClassName { get; set; } = "";
            public int RequiredSessionCount { get; set; }
            public int CompletedSessionCount { get; set; }
        }
    }

    public class AdminScheduleGroupItem
    {
        public long GroupId { get; set; }
        public long CourseId { get; set; }
        public long? TeacherId { get; set; }
        public string TeacherName { get; set; } = string.Empty;
        public string GroupName { get; set; } = string.Empty;
        public string CompactDaysText { get; set; } = string.Empty;
        public string DaysText { get; set; } = string.Empty;
        public string PatternText { get; set; } = string.Empty;
        public string TimeText { get; set; } = string.Empty;
        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int DayCount { get; set; }
        public int ClassCount { get; set; }
        public int RegistrationCount { get; set; }
        public List<AdminScheduleGroupDayItem> Days { get; set; } = new List<AdminScheduleGroupDayItem>();
    }

    public class AdminScheduleGroupDayItem
    {
        public string NormalizedDayOfWeek { get; set; } = string.Empty;
        public string DayLabel { get; set; } = string.Empty;
        public int DayOrder { get; set; }
    }

    public class AdminScheduleFormState
    {
        public long? GroupId { get; set; }
        public string GroupName { get; set; } = string.Empty;
        public long? TeacherId { get; set; }
        public string TeacherName { get; set; } = string.Empty;
        public List<string> SelectedDays { get; set; } = new List<string>();
        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }
        public int ExistingGroupCount { get; set; }
    }
}
