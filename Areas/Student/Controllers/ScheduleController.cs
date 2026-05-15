using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Student.Models.Schedule;
using TTTA.Models;

namespace TTTA.Areas.Student.Controllers
{
    [Area("Student")]
    public class ScheduleController : Controller
    {
        private readonly DataContext _context;

        public ScheduleController(DataContext dataContext)
        {
            _context = dataContext;
        }

        [HttpGet]
        public async Task<IActionResult> Index(int weekOffset = 0)
        {
            var user = await GetCurrentStudentUserAsync();
            if (user == null)
            {
                return RedirectToAction("Login", "Account", new { area = "" });
            }

            var model = await BuildScheduleViewModelAsync(user, weekOffset);
            return View(model);
        }

        private async Task<StudentScheduleViewModel> BuildScheduleViewModelAsync(Users user, int weekOffset)
        {
            var now = DateTime.Now;
            var today = DateOnly.FromDateTime(now);
            var startOfWeek = GetStartOfWeek(today).AddDays(weekOffset * 7);
            var endOfWeek = startOfWeek.AddDays(6);
            var weekRangeText = BuildWeekRangeText(startOfWeek, endOfWeek);
            var student = await _context.Students
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.UserId == user.Id);

            var weeklySchedules = new List<StudentScheduleItemResponse>();
            var enrolledScheduleGroupIds = new HashSet<long>();

            if (student != null)
            {
                var enrolledSchedules = await LoadEnrolledScheduleItemsAsync(student.Id, startOfWeek, now);
                weeklySchedules.AddRange(enrolledSchedules);

                enrolledScheduleGroupIds = enrolledSchedules
                    .Select(t => t.ScheduleGroupId)
                    .Where(t => t > 0)
                    .Distinct()
                    .ToHashSet();

                var registeredSchedules = await LoadRegisteredScheduleItemsAsync(student.Id, enrolledScheduleGroupIds, startOfWeek, now);
                weeklySchedules.AddRange(registeredSchedules);
            }

            weeklySchedules = weeklySchedules
                .OrderBy(t => t.DayOrder)
                .ThenBy(t => t.StartTime)
                .ThenBy(t => t.CourseName)
                .ToList();

            var nextSchedule = weeklySchedules
                .Where(t => t.StartDateTime >= now)
                .OrderBy(t => t.StartDateTime)
                .FirstOrDefault();

            var roomNames = weeklySchedules
                .Where(t => !t.IsPendingRegistration && !string.IsNullOrWhiteSpace(t.RoomText) && t.RoomText != "Chưa xếp phòng")
                .Select(t => t.RoomText)
                .Distinct()
                .OrderBy(t => t)
                .ToList();

            return new StudentScheduleViewModel
            {
                WeekOffset = weekOffset,
                WeekStartDate = startOfWeek,
                WeekEndDate = endOfWeek,
                WeekRangeText = weekRangeText,
                HasStudentProfile = student != null,
                WeeklySchedules = weeklySchedules,
                TodaySchedules = weeklySchedules
                    .Where(t => t.StudyDate == today)
                    .ToList(),
                WeekDays = BuildWeekDayResponses(startOfWeek, weeklySchedules, today),
                NextSchedule = nextSchedule,
                Summary = new StudentScheduleSummaryResponse
                {
                    StudentName = user.FullName,
                    TotalSessions = weeklySchedules.Count,
                    TotalClasses = weeklySchedules
                        .Where(t => t.ClassId > 0)
                        .Select(t => t.ClassId)
                        .Distinct()
                        .Count(),
                    TotalRooms = roomNames.Count,
                    PendingRegistrations = weeklySchedules.Count(t => t.IsPendingRegistration),
                    NearestSessionTime = nextSchedule?.TimeText ?? "Không còn lịch",
                    NearestSessionClassName = nextSchedule?.ClassName ?? "Tuần này đã xong",
                    NearestSessionDayText = nextSchedule?.DayText ?? "Tuần đang xem",
                    RoomSummary = roomNames.Count == 0 ? "Chưa có phòng học" : string.Join(", ", roomNames),
                    WeekDayRangeText = BuildWeekDayRangeText(startOfWeek, endOfWeek),
                    WeekRangeText = weekRangeText
                }
            };
        }

        private async Task<List<StudentScheduleItemResponse>> LoadEnrolledScheduleItemsAsync(long studentId, DateOnly startOfWeek, DateTime now)
        {
            var enrollments = await _context.Enrollments
                .AsNoTracking()
                .Where(t =>
                    t.StudentId == studentId &&
                    t.Status != "Inactive" &&
                    t.Status != "Cancelled")
                .ToListAsync();

            var classIds = enrollments
                .Select(t => t.ClassId)
                .Distinct()
                .ToList();

            if (classIds.Count == 0)
            {
                return new List<StudentScheduleItemResponse>();
            }

            var classRows = await _context.Classes
                .AsNoTracking()
                .Where(t =>
                    classIds.Contains(t.Id) &&
                    t.Status != "Inactive" &&
                    t.Status != "Cancelled")
                .ToListAsync();

            var validClassIds = classRows.Select(t => t.Id).ToList();
            if (validClassIds.Count == 0)
            {
                return new List<StudentScheduleItemResponse>();
            }

            var courseIds = classRows
                .Select(t => t.CourseId)
                .Distinct()
                .ToList();

            var roomIds = classRows
                .Select(t => t.RoomId)
                .Where(t => t > 0)
                .Distinct()
                .ToList();

            var scheduleGroupIds = classRows
                .Where(t => t.ScheduleGroupId > 0)
                .Select(t => t.ScheduleGroupId)
                .Distinct()
                .ToList();

            if (scheduleGroupIds.Count == 0)
            {
                return new List<StudentScheduleItemResponse>();
            }

            var courseSchedules = await _context.CourseSchedules
                .AsNoTracking()
                .Where(t => scheduleGroupIds.Contains(t.ScheduleGroupId))
                .ToListAsync();

            var courseRows = await _context.Courses
                .AsNoTracking()
                .Where(t => courseIds.Contains(t.Id))
                .ToListAsync();

            var roomRows = roomIds.Count == 0
                ? new List<Rooms>()
                : await _context.Rooms
                    .AsNoTracking()
                    .Where(t => roomIds.Contains(t.Id))
                    .ToListAsync();

            var teacherRows = await _context.Classes
                .AsNoTracking()
                .Where(t => validClassIds.Contains(t.Id) && t.TeacherId > 0)
                .Join(
                    _context.Teachers.AsNoTracking().Include(t => t.User),
                    classes => classes.TeacherId,
                    teacher => teacher.Id,
                    (classes, teacher) => new
                    {
                        ClassId = classes.Id,
                        TeacherName = teacher.User.FullName
                    })
                .ToListAsync();

            var classLookup = classRows.ToDictionary(t => t.Id);
            var courseLookup = courseRows.ToDictionary(t => t.Id);
            var roomLookup = roomRows.ToDictionary(t => t.Id);
            var classScheduleLookup = classRows
                .Where(t => t.ScheduleGroupId > 0)
                .GroupBy(t => t.Id)
                .ToDictionary(
                    t => t.Key,
                    t => t.Select(x => x.ScheduleGroupId).Distinct().ToList());
            var courseScheduleLookup = courseSchedules
                .GroupBy(t => t.ScheduleGroupId)
                .ToDictionary(
                    t => t.Key,
                    t => t.OrderBy(x => GetDayOrder(x.DayOfWeek)).ThenBy(x => x.StartTime).ToList());
            var teacherLookup = teacherRows
                .GroupBy(t => t.ClassId)
                .ToDictionary(
                    t => t.Key,
                    t => string.Join(", ", t.Select(x => x.TeacherName).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct()));

            var result = new List<StudentScheduleItemResponse>();

            foreach (var classId in validClassIds)
            {
                if (!classLookup.TryGetValue(classId, out var classRow))
                {
                    continue;
                }

                courseLookup.TryGetValue(classRow.CourseId, out var course);
                roomLookup.TryGetValue(classRow.RoomId, out var room);
                var teacherName = teacherLookup.GetValueOrDefault(classRow.Id, "Chưa phân công");

                if (!classScheduleLookup.TryGetValue(classRow.Id, out var classScheduleGroupIds))
                {
                    continue;
                }

                foreach (var scheduleGroupId in classScheduleGroupIds)
                {
                    if (!courseScheduleLookup.TryGetValue(scheduleGroupId, out var schedules))
                    {
                        continue;
                    }

                    foreach (var schedule in schedules)
                    {
                        var dayOfWeek = NormalizeDayOfWeek(schedule.DayOfWeek);
                        if (string.IsNullOrWhiteSpace(dayOfWeek))
                        {
                            continue;
                        }

                        var studyDate = GetDateInSelectedWeek(startOfWeek, dayOfWeek);
                        if (studyDate < classRow.StartDate)
                        {
                            continue;
                        }

                        if (course?.EndDate.HasValue == true && studyDate > DateOnly.FromDateTime(course.EndDate.Value))
                        {
                            continue;
                        }

                        result.Add(BuildScheduleItem(
                            classRow.Id,
                            classRow.CourseId,
                            scheduleGroupId,
                            classRow.ClassName,
                            course?.CourseName ?? classRow.ClassName,
                            course?.CourseCode ?? "",
                            schedule,
                            studyDate,
                            room?.Id ?? 0,
                            room?.RoomName ?? "",
                            room?.RoomCode ?? "",
                            BuildRoomText(room),
                            string.IsNullOrWhiteSpace(teacherName) ? "Chưa phân công" : teacherName,
                            BuildClassNoteText(classRow),
                            false,
                            now));
                    }
                }
            }

            return result;
        }

        private async Task<List<StudentScheduleItemResponse>> LoadRegisteredScheduleItemsAsync(long studentId, HashSet<long> enrolledScheduleGroupIds, DateOnly startOfWeek, DateTime now)
        {
            var registeredGroupIds = await _context.CourseRegistrations
                .AsNoTracking()
                .Where(t => t.StudentId == studentId && t.Status != "Cancelled")
                .Select(t => t.CourseScheduleGroupId)
                .ToListAsync();

            var scheduleGroupIds = registeredGroupIds
                .Where(t => !enrolledScheduleGroupIds.Contains(t))
                .Distinct()
                .ToList();

            if (scheduleGroupIds.Count == 0)
            {
                return new List<StudentScheduleItemResponse>();
            }

            var scheduleGroups = await _context.CourseScheduleGroups
                .AsNoTracking()
                .Where(t => scheduleGroupIds.Contains(t.Id))
                .ToListAsync();

            var courseIds = scheduleGroups
                .Select(t => t.CourseId)
                .Distinct()
                .ToList();

            var courses = await _context.Courses
                .AsNoTracking()
                .Where(t => courseIds.Contains(t.Id))
                .ToListAsync();

            var schedules = await _context.CourseSchedules
                .AsNoTracking()
                .Where(t => scheduleGroupIds.Contains(t.ScheduleGroupId))
                .ToListAsync();

            var courseLookup = courses.ToDictionary(t => t.Id);
            var scheduleLookup = schedules
                .GroupBy(t => t.ScheduleGroupId)
                .ToDictionary(
                    t => t.Key,
                    t => t.OrderBy(x => GetDayOrder(x.DayOfWeek)).ThenBy(x => x.StartTime).ToList());

            var result = new List<StudentScheduleItemResponse>();

            foreach (var group in scheduleGroups)
            {
                courseLookup.TryGetValue(group.CourseId, out var course);

                if (!scheduleLookup.TryGetValue(group.Id, out var groupSchedules))
                {
                    continue;
                }

                foreach (var schedule in groupSchedules)
                {
                    var dayOfWeek = NormalizeDayOfWeek(schedule.DayOfWeek);
                    if (string.IsNullOrWhiteSpace(dayOfWeek))
                    {
                        continue;
                    }

                    var studyDate = GetDateInSelectedWeek(startOfWeek, dayOfWeek);
                    if (course?.EndDate.HasValue == true && studyDate > DateOnly.FromDateTime(course.EndDate.Value))
                    {
                        continue;
                    }

                    var courseName = course?.CourseName ?? "Khóa học đã đăng ký";
                    var className = string.IsNullOrWhiteSpace(group.GroupName)
                        ? courseName
                        : group.GroupName;

                    result.Add(BuildScheduleItem(
                        0,
                        group.CourseId,
                        group.Id,
                        className,
                        courseName,
                        course?.CourseCode ?? "",
                        schedule,
                        studyDate,
                        0,
                        "",
                        "",
                        "Chưa xếp phòng",
                        "Chưa phân công",
                        "Đã đăng ký lịch, chờ trung tâm xếp lớp.",
                        true,
                        now));
                }
            }

            return result;
        }

        private static StudentScheduleItemResponse BuildScheduleItem(
            long classId,
            long courseId,
            long scheduleGroupId,
            string className,
            string courseName,
            string courseCode,
            CourseSchedules schedule,
            DateOnly studyDate,
            long roomId,
            string roomName,
            string roomCode,
            string roomText,
            string teacherName,
            string noteText,
            bool isPendingRegistration,
            DateTime now)
        {
            var dayOfWeek = NormalizeDayOfWeek(schedule.DayOfWeek);
            var dayOrder = GetDayOrder(dayOfWeek);
            var startDateTime = studyDate.ToDateTime(schedule.StartTime);
            var endDateTime = studyDate.ToDateTime(schedule.EndTime);
            var status = isPendingRegistration
                ? ("Chờ xếp lớp", "border-blue-100 bg-blue-50 text-blue-700")
                : BuildSessionStatus(startDateTime, endDateTime, now);

            return new StudentScheduleItemResponse
            {
                ClassId = classId,
                CourseId = courseId,
                ScheduleGroupId = scheduleGroupId,
                ClassName = className,
                CourseName = courseName,
                CourseCode = courseCode,
                DayOfWeek = dayOfWeek,
                DayText = TranslateDayOfWeek(dayOfWeek),
                DayOrder = dayOrder,
                StudyDate = studyDate,
                StudyDateText = studyDate.ToString("dd/MM/yyyy"),
                StartTime = schedule.StartTime,
                EndTime = schedule.EndTime,
                StartDateTime = startDateTime,
                EndDateTime = endDateTime,
                TimeText = FormatTimeRange(schedule.StartTime, schedule.EndTime),
                ScheduleText = TranslateDayOfWeek(dayOfWeek) + ", " + FormatTimeRange(schedule.StartTime, schedule.EndTime),
                RoomId = roomId,
                RoomName = roomName,
                RoomCode = roomCode,
                RoomText = roomText,
                TeacherName = teacherName,
                NoteText = noteText,
                StatusText = status.Item1,
                StatusClass = status.Item2,
                CardClass = GetCardClass(dayOrder),
                AccentClass = GetAccentClass(dayOrder),
                IsPendingRegistration = isPendingRegistration
            };
        }

        private async Task<Users?> GetCurrentStudentUserAsync()
        {
            var role = HttpContext.Session.GetString("StudentRole");
            if (role != "Student")
            {
                TempData["ToastMessage"] = "Phiên đăng nhập không hợp lệ.";
                TempData["ToastType"] = "error";
                return null;
            }

            var studentUserIdText = HttpContext.Session.GetString("StudentId");
            if (string.IsNullOrWhiteSpace(studentUserIdText) || !long.TryParse(studentUserIdText, out var studentUserId))
            {
                TempData["ToastMessage"] = "Không xác định được học viên hiện tại.";
                TempData["ToastType"] = "error";
                return null;
            }

            var user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == studentUserId && t.Role == "Student");

            if (user == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy tài khoản học viên.";
                TempData["ToastType"] = "error";
            }

            return user;
        }

        private static List<StudentScheduleDayResponse> BuildWeekDayResponses(DateOnly startOfWeek, List<StudentScheduleItemResponse> schedules, DateOnly today)
        {
            var days = new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };

            return days
                .Select((day, index) =>
                {
                    var date = startOfWeek.AddDays(index);

                    return new StudentScheduleDayResponse
                    {
                        DayOfWeek = day,
                        DayText = TranslateDayOfWeek(day),
                        DateText = date.ToString("dd/MM"),
                        DayOrder = index + 1,
                        IsToday = date == today,
                        Items = schedules
                            .Where(t => t.DayOfWeek == day)
                            .OrderBy(t => t.StartTime)
                            .ThenBy(t => t.CourseName)
                            .ToList()
                    };
                })
                .ToList();
        }

        private static string BuildClassNoteText(Classes classRow)
        {
            if (classRow.Status == "Planned")
            {
                return "Lớp dự kiến bắt đầu từ " + classRow.StartDate.ToString("dd/MM/yyyy") + ".";
            }

            return "Có mặt trước giờ học 10 phút.";
        }

        private static string BuildRoomText(Rooms? room)
        {
            if (room == null)
            {
                return "Chưa xếp phòng";
            }

            if (!string.IsNullOrWhiteSpace(room.RoomCode))
            {
                return "Phòng " + room.RoomCode.Trim();
            }

            if (!string.IsNullOrWhiteSpace(room.RoomName))
            {
                return room.RoomName.Trim();
            }

            return "Chưa xếp phòng";
        }

        private static (string, string) BuildSessionStatus(DateTime startDateTime, DateTime endDateTime, DateTime now)
        {
            if (now >= startDateTime && now <= endDateTime)
            {
                return ("Đang diễn ra", "border-emerald-100 bg-emerald-50 text-emerald-700");
            }

            if (now < startDateTime)
            {
                return ("Sắp diễn ra", "border-blue-100 bg-blue-50 text-blue-700");
            }

            return ("Đã học", "border-slate-200 bg-slate-100 text-slate-600");
        }

        private static DateOnly GetStartOfWeek(DateOnly date)
        {
            var dayOfWeek = date.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)date.DayOfWeek;
            return date.AddDays(1 - dayOfWeek);
        }

        private static DateOnly GetDateInSelectedWeek(DateOnly startOfWeek, string dayOfWeek)
        {
            var dayOrder = GetDayOrder(dayOfWeek);
            return dayOrder >= 1 && dayOrder <= 7
                ? startOfWeek.AddDays(dayOrder - 1)
                : startOfWeek;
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
                "monday" or "thứ 2" or "thứ hai" or "thu 2" or "thu hai" or "t2" => "Monday",
                "tuesday" or "thứ 3" or "thứ ba" or "thu 3" or "thu ba" or "t3" => "Tuesday",
                "wednesday" or "thứ 4" or "thứ tư" or "thu 4" or "thu tu" or "t4" => "Wednesday",
                "thursday" or "thứ 5" or "thứ năm" or "thu 5" or "thu nam" or "t5" => "Thursday",
                "friday" or "thứ 6" or "thứ sáu" or "thu 6" or "thu sau" or "t6" => "Friday",
                "saturday" or "thứ 7" or "thứ bảy" or "thu 7" or "thu bay" or "t7" => "Saturday",
                "sunday" or "chủ nhật" or "chu nhat" or "cn" => "Sunday",
                _ => string.Empty
            };
        }

        private static string FormatTimeRange(TimeOnly startTime, TimeOnly endTime)
        {
            return startTime.ToString("HH:mm") + " - " + endTime.ToString("HH:mm");
        }

        private static string BuildWeekRangeText(DateOnly startOfWeek, DateOnly endOfWeek)
        {
            return startOfWeek.ToString("dd/MM/yyyy") + " đến " + endOfWeek.ToString("dd/MM/yyyy");
        }

        private static string BuildWeekDayRangeText(DateOnly startOfWeek, DateOnly endOfWeek)
        {
            if (startOfWeek.Month == endOfWeek.Month && startOfWeek.Year == endOfWeek.Year)
            {
                return startOfWeek.Day.ToString("00") + " - " + endOfWeek.Day.ToString("00");
            }

            return startOfWeek.ToString("dd/MM") + " - " + endOfWeek.ToString("dd/MM");
        }

        private static string GetCardClass(int dayOrder)
        {
            return dayOrder switch
            {
                1 => "border-blue-100 bg-blue-50",
                2 => "border-cyan-100 bg-cyan-50",
                3 => "border-emerald-100 bg-emerald-50",
                4 => "border-violet-100 bg-violet-50",
                5 => "border-amber-100 bg-amber-50",
                6 => "border-fuchsia-100 bg-fuchsia-50",
                7 => "border-rose-100 bg-rose-50",
                _ => "border-slate-200 bg-slate-50"
            };
        }

        private static string GetAccentClass(int dayOrder)
        {
            return dayOrder switch
            {
                1 => "text-blue-700",
                2 => "text-cyan-700",
                3 => "text-emerald-700",
                4 => "text-violet-700",
                5 => "text-amber-700",
                6 => "text-fuchsia-700",
                7 => "text-rose-700",
                _ => "text-slate-700"
            };
        }
    }
}
