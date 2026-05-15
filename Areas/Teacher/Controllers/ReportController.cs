using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Teacher.Models.Report;
using TTTA.Models;

namespace TTTA.Areas.Teacher.Controllers
{
    [Area("Teacher")]
    public class ReportController : Controller
    {
        private const string TeachingReportUploadRoot = "File/teacher-reports";
        private const long MaxReportFileSize = 20 * 1024 * 1024;
        private static readonly HashSet<string> AllowedReportFileExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".xlsm", ".ppt", ".pptx",
            ".txt", ".csv", ".jpg", ".jpeg", ".png", ".webp", ".zip", ".rar"
        };

        private readonly DataContext _context;
        private readonly IWebHostEnvironment _environment;

        public ReportController(DataContext dataContext, IWebHostEnvironment environment)
        {
            _context = dataContext;
            _environment = environment;
        }

        [HttpGet]
        public IActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> TeacherAttendance()
        {
            var teacher = await GetCurrentTeacherAsync();
            if (teacher == null)
            {
                return RedirectToAction("Index", "Login");
            }

            ViewData["Title"] = "Chấm công giáo viên";
            var model = await BuildTeacherAttendanceViewModelAsync(teacher);
            return View(model);
        }

        [HttpPost]
        [AutoValidateAntiforgeryToken]
        public async Task<IActionResult> TeacherAttendance(TeacherAttendanceActionRequest request)
        {
            var teacher = await GetCurrentTeacherAsync(false);
            if (teacher == null)
            {
                return RedirectToAction("Index", "Login");
            }

            var today = DateOnly.FromDateTime(DateTime.Now);
            if (request.ClassId <= 0)
            {
                TempData["ToastMessage"] = "Lớp học không hợp lệ.";
                TempData["ToastType"] = "error";
                return View(await BuildTeacherAttendanceViewModelAsync(teacher));
            }

            if (request.AttendanceDate != today)
            {
                TempData["ToastMessage"] = "Chỉ được chấm công theo ngày hiện tại.";
                TempData["ToastType"] = "error";
                return View(await BuildTeacherAttendanceViewModelAsync(teacher));
            }

            if (request.ActionType != "CheckIn" && request.ActionType != "CheckOut")
            {
                TempData["ToastMessage"] = "Thao tác chấm công không hợp lệ.";
                TempData["ToastType"] = "error";
                return View(await BuildTeacherAttendanceViewModelAsync(teacher));
            }

            var todayDayOfWeek = MapDayOfWeek(today.DayOfWeek);
            var scheduleRow = await _context.Classes
                .Where(classes => classes.TeacherId == teacher.Id && classes.Id == request.ClassId)
                .Join(
                    _context.CourseSchedules.AsNoTracking().Where(cs => cs.DayOfWeek == todayDayOfWeek),
                    classes => classes.ScheduleGroupId,
                    courseSchedule => courseSchedule.ScheduleGroupId,
                    (classes, courseSchedule) => new
                    {
                        ClassId = classes.Id,
                        classes.RoomId,
                        classes.ClassName,
                        courseSchedule.DayOfWeek,
                        courseSchedule.StartTime,
                        courseSchedule.EndTime
                    })
                .OrderBy(x => x.StartTime)
                .FirstOrDefaultAsync();

            if (scheduleRow == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy lịch dạy của lớp này trong hôm nay.";
                TempData["ToastType"] = "error";
                return View(await BuildTeacherAttendanceViewModelAsync(teacher));
            }

            var now = DateTime.Now;
            var sessionStartDateTime = today.ToDateTime(scheduleRow.StartTime);
            var sessionEndDateTime = today.ToDateTime(scheduleRow.EndTime);

            var classSession = await _context.ClassSessions
                .FirstOrDefaultAsync(cs => cs.ClassId == request.ClassId && cs.StudyDate == today);

            if (request.ActionType == "CheckIn")
            {
                if (now < sessionStartDateTime)
                {
                    TempData["ToastMessage"] = "Chua the cham cong vao truoc " + scheduleRow.StartTime.ToString("HH:mm") + ".";
                    TempData["ToastType"] = "error";
                    return RedirectToAction(nameof(TeacherAttendance));
                }

                if (classSession == null)
                {
                    var previousSessionCount = await _context.ClassSessions
                        .AsNoTracking()
                        .CountAsync(cs => cs.ClassId == request.ClassId && cs.StudyDate < today);

                    classSession = new ClassSessions
                    {
                        ClassId = request.ClassId,
                        SessionNumber = previousSessionCount + 1,
                        StudyDate = today,
                        IsAttendanceTaken = false,
                        IsLocked = false,
                        CreatedAt = now,
                        UpdatedAt = now
                    };

                    _context.ClassSessions.Add(classSession);
                    await _context.SaveChangesAsync();
                }

                var existingTeacherAttendance = await _context.TeacherAttendances
                    .FirstOrDefaultAsync(x => x.ClassSessionId == classSession.Id && x.TeacherId == teacher.Id);

                if (existingTeacherAttendance != null && existingTeacherAttendance.CheckInAt != default)
                {
                    TempData["ToastMessage"] = "Bạn đã chấm công vào cho lớp này rồi.";
                    TempData["ToastType"] = "error";
                    return RedirectToAction(nameof(TeacherAttendance));
                }

                if (existingTeacherAttendance == null)
                {
                    existingTeacherAttendance = new TeacherAttendances
                    {
                        ClassSessionId = classSession.Id,
                        TeacherId = teacher.Id,
                        CheckInAt = now,
                        Status = "CheckedIn",
                        CreatedAt = now,
                        UpdatedAt = now
                    };

                    _context.TeacherAttendances.Add(existingTeacherAttendance);
                }
                else
                {
                    existingTeacherAttendance.CheckInAt = now;
                    existingTeacherAttendance.CheckOutAt = null;
                    existingTeacherAttendance.Status = "CheckedIn";
                    existingTeacherAttendance.UpdatedAt = now;
                }

                await _context.SaveChangesAsync();

                TempData["ToastMessage"] = "Chấm công vào thành công.";
                TempData["ToastType"] = "success";
                return RedirectToAction(nameof(TeacherAttendance));
            }

            if (classSession == null)
            {
                TempData["ToastMessage"] = "Bạn chưa chấm công vào cho lớp này.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(TeacherAttendance));
            }

            var teacherAttendance = await _context.TeacherAttendances
                .FirstOrDefaultAsync(x => x.ClassSessionId == classSession.Id && x.TeacherId == teacher.Id);

            if (teacherAttendance == null || teacherAttendance.Status == "NotMarked" || teacherAttendance.Status == "Absent" || teacherAttendance.CheckInAt == default)
            {
                TempData["ToastMessage"] = "Bạn cần chấm công vào trước khi chấm công ra.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(TeacherAttendance));
            }

            if (teacherAttendance.CheckOutAt.HasValue)
            {
                TempData["ToastMessage"] = "Bạn đã chấm công ra cho lớp này rồi.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(TeacherAttendance));
            }

            if (now < sessionEndDateTime)
            {
                TempData["ToastMessage"] = "Chưa thể chấm công ra trước " + scheduleRow.EndTime.ToString("HH:mm") + ".";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(TeacherAttendance));
            }

            teacherAttendance.CheckOutAt = now;
            teacherAttendance.Status = "Completed";
            teacherAttendance.UpdatedAt = now;
            await _context.SaveChangesAsync();

            TempData["ToastMessage"] = "Chấm công ra thành công.";
            TempData["ToastType"] = "success";
            return RedirectToAction(nameof(TeacherAttendance));
        }

        [HttpGet]
        public async Task<IActionResult> TeachingReport()
        {
            var teacher = await GetCurrentTeacherAsync();
            if (teacher == null)
            {
                return RedirectToAction("Index", "Login");
            }

            ViewData["Title"] = "Gửi báo cáo";
            var model = await BuildTeachingReportPageViewModelAsync(teacher, new TeachingReportSubmitRequest());
            return View(model);
        }

        [HttpPost]
        [AutoValidateAntiforgeryToken]
        public async Task<IActionResult> TeachingReport(TeachingReportSubmitRequest request)
        {
            var teacher = await GetCurrentTeacherAsync();
            if (teacher == null)
            {
                return RedirectToAction("Index", "Login");
            }

            ViewData["Title"] = "Gửi báo cáo";
            var selectedClass = await GetTeachingReportClassOptionAsync(teacher.Id, request.ClassId);
            if (selectedClass == null)
            {
                TempData["ToastMessage"] = "Lớp báo cáo không hợp lệ.";
                TempData["ToastType"] = "error";
                return View(await BuildTeachingReportPageViewModelAsync(teacher, request));
            }

            var files = request.Files?
                .Where(file => file != null && file.Length > 0)
                .ToList() ?? new List<Microsoft.AspNetCore.Http.IFormFile>();

            if (string.IsNullOrWhiteSpace(request.TaughtContent) &&
                string.IsNullOrWhiteSpace(request.ClassEvaluation) &&
                string.IsNullOrWhiteSpace(request.NextPlan) &&
                files.Count == 0)
            {
                TempData["ToastMessage"] = "Vui lòng nhập nội dung báo cáo hoặc đính kèm tệp.";
                TempData["ToastType"] = "error";
                return View(await BuildTeachingReportPageViewModelAsync(teacher, request));
            }

            if (files.Count > 10)
            {
                TempData["ToastMessage"] = "Mỗi báo cáo chỉ được gửi tối đa 10 tệp.";
                TempData["ToastType"] = "error";
                return View(await BuildTeachingReportPageViewModelAsync(teacher, request));
            }

            foreach (var file in files)
            {
                var extension = Path.GetExtension(file.FileName);
                if (file.Length > MaxReportFileSize || !AllowedReportFileExtensions.Contains(extension))
                {
                    TempData["ToastMessage"] = "Tệp " + Path.GetFileName(file.FileName) + " không hợp lệ. Chỉ hỗ trợ tài liệu, ảnh, file nén và dung lượng tối đa 20MB/tệp.";
                    TempData["ToastType"] = "error";
                    return View(await BuildTeachingReportPageViewModelAsync(teacher, request));
                }
            }

            var report = await SaveTeachingReportAsync(teacher, selectedClass, request, files);

            TempData["ToastMessage"] = "Đã gửi báo cáo và " + report.Attachments.Count + " tệp đính kèm đến quản lý.";
            TempData["ToastType"] = "success";
            return RedirectToAction(nameof(TeachingReport));
        }

        private async Task<TeachingReportPageViewModel> BuildTeachingReportPageViewModelAsync(Teachers teacher, TeachingReportSubmitRequest request)
        {
            var classes = await BuildTeachingReportClassOptionsAsync(teacher.Id);
            if (request.ClassId <= 0 && classes.Count > 0)
            {
                request.ClassId = classes[0].ClassId;
            }

            var sentReportCount = await _context.TeacherReports
                .AsNoTracking()
                .CountAsync(x => x.TeacherId == teacher.Id);

            return new TeachingReportPageViewModel
            {
                Request = request,
                Classes = classes,
                SentReportCount = sentReportCount
            };
        }

        private async Task<List<TeachingReportClassOption>> BuildTeachingReportClassOptionsAsync(long teacherId)
        {
            var classRows = await _context.Classes
                .AsNoTracking()
                .Where(classes => classes.TeacherId == teacherId)
                .Join(
                    _context.Courses.AsNoTracking(),
                    classes => classes.CourseId,
                    course => course.Id,
                    (classes, course) => new
                    {
                        ClassId = classes.Id,
                        classes.RoomId,
                        classes.ClassName,
                        course.CourseCode,
                        course.CourseName
                    })
                .Join(
                    _context.Rooms.AsNoTracking(),
                    item => item.RoomId,
                    room => room.Id,
                    (item, room) => new TeachingReportClassOption
                    {
                        ClassId = item.ClassId,
                        ClassName = item.ClassName,
                        CourseCode = item.CourseCode,
                        CourseName = item.CourseName,
                        RoomName = room.RoomName
                    })
                .OrderBy(x => x.ClassName)
                .ToListAsync();

            var classIds = classRows.Select(x => x.ClassId).ToList();
            var scheduleRows = classIds.Count == 0
                ? new List<TeachingReportScheduleRow>()
                : await _context.Classes
                    .AsNoTracking()
                    .Where(cs => classIds.Contains(cs.Id))
                    .Join(
                        _context.CourseSchedules.AsNoTracking(),
                        classes => classes.ScheduleGroupId,
                        courseSchedule => courseSchedule.ScheduleGroupId,
                        (classes, courseSchedule) => new TeachingReportScheduleRow
                        {
                            ClassId = classes.Id,
                            DayOfWeek = courseSchedule.DayOfWeek,
                            StartTime = courseSchedule.StartTime,
                            EndTime = courseSchedule.EndTime
                        })
                    .ToListAsync();

            var scheduleLookup = scheduleRows
                .GroupBy(x => x.ClassId)
                .ToDictionary(
                    g => g.Key,
                    g => g
                        .OrderBy(x => GetDayOrder(x.DayOfWeek))
                        .ThenBy(x => x.StartTime)
                        .ToList());

            foreach (var classRow in classRows)
            {
                classRow.ScheduleText = BuildTeachingReportScheduleSummary(
                    scheduleLookup.GetValueOrDefault(classRow.ClassId, new List<TeachingReportScheduleRow>()));
            }

            return classRows;
        }

        private async Task<TeachingReportClassOption?> GetTeachingReportClassOptionAsync(long teacherId, long classId)
        {
            var classes = await BuildTeachingReportClassOptionsAsync(teacherId);
            return classes.FirstOrDefault(x => x.ClassId == classId);
        }

        private async Task<TeachingReportRecord> SaveTeachingReportAsync(
            Teachers teacher,
            TeachingReportClassOption selectedClass,
            TeachingReportSubmitRequest request,
            List<Microsoft.AspNetCore.Http.IFormFile> files)
        {
            var now = DateTime.Now;
            var reportId = now.ToString("yyyyMMddHHmmss") + "-" + teacher.Id + "-" + Guid.NewGuid().ToString("N")[..8];
            var uploadRoot = GetTeachingReportUploadRootPath();
            var reportFolder = Path.Combine(uploadRoot, reportId);

            var attachments = new List<TeachingReportAttachmentRecord>();
            foreach (var file in files)
            {
                Directory.CreateDirectory(reportFolder);

                var originalFileName = Path.GetFileName(file.FileName);
                var extension = Path.GetExtension(originalFileName);
                var safeBaseName = SanitizeFileName(Path.GetFileNameWithoutExtension(originalFileName));
                if (string.IsNullOrWhiteSpace(safeBaseName))
                {
                    safeBaseName = "tep-dinh-kem";
                }

                var storedFileName = safeBaseName + "-" + Guid.NewGuid().ToString("N")[..8] + extension.ToLowerInvariant();
                var filePath = Path.Combine(reportFolder, storedFileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }

                attachments.Add(new TeachingReportAttachmentRecord
                {
                    OriginalFileName = originalFileName,
                    StoredFileName = storedFileName,
                    RelativeUrl = "/" + TeachingReportUploadRoot.Replace("\\", "/") + "/" + reportId + "/" + storedFileName,
                    ContentType = file.ContentType ?? "",
                    Size = file.Length
                });
            }

            var report = new TeachingReportRecord
            {
                Id = reportId,
                TeacherId = teacher.Id,
                TeacherName = teacher.User.FullName ?? "",
                TeacherEmail = teacher.User.Email ?? "",
                ClassId = selectedClass.ClassId,
                ClassName = selectedClass.ClassName,
                CourseCode = selectedClass.CourseCode,
                CourseName = selectedClass.CourseName,
                RoomName = selectedClass.RoomName,
                ScheduleText = selectedClass.ScheduleText,
                EvaluationType = NormalizeTeachingReportEvaluationTypeCode(request.EvaluationType),
                TaughtContent = request.TaughtContent?.Trim() ?? "",
                ClassEvaluation = request.ClassEvaluation?.Trim() ?? "",
                NextPlan = request.NextPlan?.Trim() ?? "",
                SubmittedAt = now,
                Attachments = attachments
            };

            _context.TeacherReports.Add(new TeacherReports
            {
                TeacherId = teacher.Id,
                ClassId = selectedClass.ClassId,
                EvaluationType = report.EvaluationType,
                TaughtContent = report.TaughtContent,
                ClassEvaluation = report.ClassEvaluation,
                NextPlan = report.NextPlan,
                AttachmentsJson = JsonSerializer.Serialize(attachments),
                IsRead = false,
                SubmittedAt = now
            });

            await _context.SaveChangesAsync();
            return report;
        }

        private List<TeachingReportRecord> LoadTeachingReportRecords()
        {
            var uploadRoot = GetTeachingReportUploadRootPath();
            if (!Directory.Exists(uploadRoot))
            {
                return new List<TeachingReportRecord>();
            }

            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            return Directory
                .EnumerateFiles(uploadRoot, "report.json", SearchOption.AllDirectories)
                .Select(path =>
                {
                    try
                    {
                        var json = System.IO.File.ReadAllText(path);
                        return JsonSerializer.Deserialize<TeachingReportRecord>(json, options);
                    }
                    catch
                    {
                        return null;
                    }
                })
                .Where(x => x != null)
                .Cast<TeachingReportRecord>()
                .OrderByDescending(x => x.SubmittedAt)
                .ToList();
        }

        private string GetTeachingReportUploadRootPath()
        {
            var webRootPath = string.IsNullOrWhiteSpace(_environment.WebRootPath)
                ? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot")
                : _environment.WebRootPath;

            return Path.Combine(webRootPath, TeachingReportUploadRoot);
        }

        private static string NormalizeTeachingReportEvaluationType(string? value)
        {
            return value switch
            {
                "CuoiBuoi" => "Cuối buổi",
                _ => "Định kỳ"
            };
        }

        private static string NormalizeTeachingReportEvaluationTypeCode(string? value)
        {
            return value == "CuoiBuoi" ? "CuoiBuoi" : "DinhKy";
        }

        private static string BuildTeachingReportScheduleSummary(List<TeachingReportScheduleRow> schedules)
        {
            if (schedules.Count == 0)
            {
                return "Chưa gán lịch";
            }

            return string.Join(", ", schedules
                .OrderBy(x => GetDayOrder(x.DayOfWeek))
                .ThenBy(x => x.StartTime)
                .Select(x => TranslateDayOfWeek(x.DayOfWeek) + " " + x.StartTime.ToString("HH:mm") + " - " + x.EndTime.ToString("HH:mm")));
        }

        private static string SanitizeFileName(string value)
        {
            var invalidChars = Path.GetInvalidFileNameChars();
            var safeChars = value
                .Trim()
                .Select(ch => invalidChars.Contains(ch) ? '-' : ch)
                .ToArray();

            return new string(safeChars).Replace(" ", "-");
        }

        private async Task<TeacherAttendanceViewModel> BuildTeacherAttendanceViewModelAsync(Teachers teacher)
        {
            var today = DateOnly.FromDateTime(DateTime.Now);
            var now = DateTime.Now;
            var todayDayOfWeek = MapDayOfWeek(today.DayOfWeek);

            var scheduleRows = await _context.Classes
                .AsNoTracking()
                .Where(classes => classes.TeacherId == teacher.Id)
                .Join(
                    _context.CourseSchedules.AsNoTracking().Where(cs => cs.DayOfWeek == todayDayOfWeek),
                    classes => classes.ScheduleGroupId,
                    courseSchedule => courseSchedule.ScheduleGroupId,
                    (classes, courseSchedule) => new
                    {
                        ClassId = classes.Id,
                        classes.CourseId,
                        classes.RoomId,
                        classes.ClassName,
                        courseSchedule.DayOfWeek,
                        courseSchedule.StartTime,
                        courseSchedule.EndTime
                    })
                .Join(
                    _context.Rooms.AsNoTracking(),
                    item => item.RoomId,
                    room => room.Id,
                    (item, room) => new
                    {
                        item.ClassId,
                        item.CourseId,
                        item.ClassName,
                        item.DayOfWeek,
                        item.StartTime,
                        item.EndTime,
                        room.RoomName
                    })
                .Join(
                    _context.Courses.AsNoTracking(),
                    item => item.CourseId,
                    course => course.Id,
                    (item, course) => new TeacherAttendanceClassResponse
                    {
                        ClassId = item.ClassId,
                        CourseId = item.CourseId,
                        ClassName = item.ClassName,
                        CourseName = course.CourseName,
                        CourseCode = course.CourseCode,
                        RoomName = item.RoomName,
                        StartTime = item.StartTime,
                        EndTime = item.EndTime,
                        TimeText = item.StartTime.ToString("HH:mm") + " - " + item.EndTime.ToString("HH:mm")
                    })
                .OrderBy(x => x.StartTime)
                .ThenBy(x => x.ClassName)
                .ToListAsync();

            var classIds = scheduleRows.Select(x => x.ClassId).Distinct().ToList();

            var studentCountLookup = classIds.Count == 0
                ? new Dictionary<long, int>()
                : await _context.Enrollments
                    .AsNoTracking()
                    .Where(x => classIds.Contains(x.ClassId))
                    .GroupBy(x => x.ClassId)
                    .Select(g => new
                    {
                        ClassId = g.Key,
                        Count = g.Select(x => x.StudentId).Distinct().Count()
                    })
                    .ToDictionaryAsync(x => x.ClassId, x => x.Count);

            var existingSessions = classIds.Count == 0
                ? new List<ClassSessions>()
                : await _context.ClassSessions
                    .AsNoTracking()
                    .Where(x => x.ClassId.HasValue && classIds.Contains(x.ClassId.Value) && x.StudyDate == today)
                    .ToListAsync();

            var existingSessionIds = existingSessions.Select(x => x.Id).ToList();
            var teacherAttendances = existingSessionIds.Count == 0
                ? new List<TeacherAttendances>()
                : await _context.TeacherAttendances
                    .AsNoTracking()
                    .Where(x => existingSessionIds.Contains(x.ClassSessionId) && x.TeacherId == teacher.Id)
                    .ToListAsync();

            var visibleScheduleRows = new List<TeacherAttendanceClassResponse>();
            foreach (var item in scheduleRows)
            {
                item.StudentCount = studentCountLookup.GetValueOrDefault(item.ClassId);

                var classSession = existingSessions.FirstOrDefault(x => x.ClassId == item.ClassId);
                var teacherAttendance = classSession == null
                    ? null
                    : teacherAttendances.FirstOrDefault(x => x.ClassSessionId == classSession.Id);

                item.SessionNumber = classSession?.SessionNumber ?? 0;
                item.AttendanceDate = today;
                item.ClassSessionId = classSession?.Id;
                item.CheckInAtText = teacherAttendance != null && teacherAttendance.Status != "NotMarked" && teacherAttendance.CheckInAt != default
                    ? teacherAttendance.CheckInAt.ToString("HH:mm:ss")
                    : "Chưa chấm công vào";
                item.CheckOutAtText = teacherAttendance?.CheckOutAt.HasValue == true
                    ? teacherAttendance.CheckOutAt.Value.ToString("HH:mm:ss")
                    : "Chưa chấm công ra";

                var sessionStartDateTime = today.ToDateTime(item.StartTime);
                var sessionEndDateTime = today.ToDateTime(item.EndTime);

                if (now < sessionStartDateTime && teacherAttendance == null)
                {
                    continue;
                }

                var currentStatus = NormalizeTeacherAttendanceStatus(teacherAttendance);

                if (currentStatus == "Absent")
                {
                    item.Status = "Absent";
                    item.StatusText = "Vắng mặt";
                    item.StatusClass = "border-rose-100 bg-rose-50 text-rose-700";
                    item.AllowCheckIn = false;
                    item.AllowCheckOut = false;
                    item.ActionHint = "Buổi học này đã được đánh dấu vắng mặt.";
                }
                else if (currentStatus == "Completed")
                {
                    item.Status = "Completed";
                    item.StatusText = "Đã chấm công";
                    item.StatusClass = "border-emerald-100 bg-emerald-50 text-emerald-700";
                    item.AllowCheckIn = false;
                    item.AllowCheckOut = false;
                    item.ActionHint = "Đã hoàn tất chấm công cho buổi học này.";
                }
                else if (currentStatus == "CheckedIn")
                {
                    item.Status = "CheckedIn";
                    item.StatusText = "Đã chấm công vào";
                    item.StatusClass = "border-blue-100 bg-blue-50 text-blue-700";
                    item.AllowCheckIn = false;
                    item.AllowCheckOut = now >= sessionEndDateTime;
                    item.ActionHint = item.AllowCheckOut
                        ? "Đã đến giờ, bạn có thể chấm công ra."
                        : "Được chấm công ra sau " + item.EndTime.ToString("HH:mm") + ".";
                }
                else
                {
                    item.Status = "NotMarked";
                    item.StatusText = "Chưa chấm công";
                    item.StatusClass = "border-amber-100 bg-amber-50 text-amber-700";
                    item.AllowCheckIn = now >= sessionStartDateTime;
                    item.AllowCheckOut = false;
                    item.ActionHint = now < sessionStartDateTime
                        ? "Buổi học sẽ bắt đầu lúc " + item.StartTime.ToString("HH:mm") + "."
                        : "Có thể chấm công vào theo thời gian thực.";
                }

                visibleScheduleRows.Add(item);
            }

            var checkedInCount = visibleScheduleRows.Count(x => x.Status == "CheckedIn");
            var checkedOutCount = visibleScheduleRows.Count(x => x.Status == "Completed");
            var notMarkedCount = visibleScheduleRows.Count(x => x.Status == "NotMarked");
            var absentCount = visibleScheduleRows.Count(x => x.Status == "Absent");

            var overallStatusText = checkedInCount > 0
                ? "Đang dạy"
                : checkedOutCount == visibleScheduleRows.Count && visibleScheduleRows.Count > 0
                    ? "Hoàn tất"
                    : absentCount == visibleScheduleRows.Count && visibleScheduleRows.Count > 0
                        ? "Vắng mặt"
                    : notMarkedCount > 0
                        ? "Chờ chấm công"
                        : "Chưa có lịch";

            var overallStatusNote = checkedInCount > 0
                ? "Có lớp cần chấm công ra"
                : checkedOutCount == visibleScheduleRows.Count && visibleScheduleRows.Count > 0
                    ? "Tất cả buổi học hôm nay đã hoàn tất"
                    : absentCount > 0
                        ? "Có buổi học được đánh dấu vắng mặt"
                    : notMarkedCount > 0
                        ? "Có lớp cần chấm công vào"
                        : "Hôm nay chưa có lớp được phân công";

            return new TeacherAttendanceViewModel
            {
                Summary = new TeacherAttendanceSummaryResponse
                {
                    WorkingDateText = today.ToString("dd/MM/yyyy"),
                    CurrentTimeText = now.ToString("HH:mm:ss"),
                    TotalClasses = visibleScheduleRows.Count,
                    CheckedInClasses = checkedInCount,
                    CheckedOutClasses = checkedOutCount,
                    OverallStatusText = overallStatusText,
                    OverallStatusNote = overallStatusNote
                },
                Items = visibleScheduleRows
            };
        }

        private async Task<Teachers?> GetCurrentTeacherAsync(bool asNoTracking = true)
        {
            var role = HttpContext.Session.GetString("TeacherRole");
            if (role != "Teacher")
            {
                return null;
            }

            var teacherUserIdText = HttpContext.Session.GetString("TeacherId");
            if (string.IsNullOrWhiteSpace(teacherUserIdText) || !long.TryParse(teacherUserIdText, out var teacherUserId))
            {
                TempData["ToastMessage"] = "Phiên đăng nhập không hợp lệ.";
                TempData["ToastType"] = "error";
                return null;
            }

            IQueryable<Teachers> query = _context.Teachers.Include(t => t.User);
            if (asNoTracking)
            {
                query = query.AsNoTracking();
            }

            var teacher = await query.FirstOrDefaultAsync(t => t.UserId == teacherUserId);
            if (teacher == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy thông tin giáo viên.";
                TempData["ToastType"] = "error";
                return null;
            }

            return teacher;
        }

        private static string MapDayOfWeek(DayOfWeek dayOfWeek)
        {
            return dayOfWeek switch
            {
                DayOfWeek.Monday => "Monday",
                DayOfWeek.Tuesday => "Tuesday",
                DayOfWeek.Wednesday => "Wednesday",
                DayOfWeek.Thursday => "Thursday",
                DayOfWeek.Friday => "Friday",
                DayOfWeek.Saturday => "Saturday",
                DayOfWeek.Sunday => "Sunday",
                _ => string.Empty
            };
        }

        private static int GetDayOrder(string dayOfWeek)
        {
            return dayOfWeek switch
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
            return dayOfWeek switch
            {
                "Monday" => "Thứ 2",
                "Tuesday" => "Thứ 3",
                "Wednesday" => "Thứ 4",
                "Thursday" => "Thứ 5",
                "Friday" => "Thứ 6",
                "Saturday" => "Thứ 7",
                "Sunday" => "Chủ nhật",
                _ => dayOfWeek
            };
        }

        private static string NormalizeTeacherAttendanceStatus(TeacherAttendances? teacherAttendance)
        {
            if (teacherAttendance == null)
            {
                return "NotMarked";
            }

            return teacherAttendance.Status switch
            {
                "CheckedIn" => "CheckedIn",
                "Completed" => "Completed",
                "Absent" => "Absent",
                _ => "NotMarked"
            };
        }

        private sealed class TeachingReportScheduleRow
        {
            public long ClassId { get; set; }
            public string DayOfWeek { get; set; } = "";
            public TimeOnly StartTime { get; set; }
            public TimeOnly EndTime { get; set; }
        }
    }
}
