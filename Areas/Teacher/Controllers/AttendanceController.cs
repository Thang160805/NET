using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Teacher.Models.Attendence;
using TTTA.Models;

namespace TTTA.Areas.Teacher.Controllers
{
    [Area("Teacher")]
    public class AttendanceController : Controller
    {
        private const decimal MinimumRequiredAttendanceScore = 5m;

        private readonly DataContext _context;
        public AttendanceController(DataContext dataContext)
        {
            _context = dataContext;
        }

        [HttpGet]
        public async Task<IActionResult> Index(long? classId, int? sessionNumber = null, DateOnly? attendanceDate = null)
        {
            var teacher = await GetCurrentTeacherAsync();
            if (teacher == null)
            {
                return RedirectToAction("Index", "Login");
            }

            var model = await BuildAttendanceViewModelAsync(teacher, classId, sessionNumber, attendanceDate);
            return await RenderAttendanceIndexAsync(model);
        }

        [HttpPost]
        [AutoValidateAntiforgeryToken]
        public async Task<IActionResult> Index(SaveAttendanceRequest request)
        {
            var teacher = await GetCurrentTeacherAsync();
            if (teacher == null)
            {
                return RedirectToAction("Index", "Login");
            }

            if (!request.ClassId.HasValue || request.ClassId.Value <= 0)
            {
                TempData["ToastMessage"] = "Lớp học không hợp lệ.";
                TempData["ToastType"] = "error";
                return await RenderAttendanceIndexAsync(await BuildAttendanceViewModelAsync(teacher, null, 1, DateOnly.FromDateTime(DateTime.Now)));
            }

            var selectedClassId = request.ClassId.Value;

            if (request.SessionNumber <= 0)
            {
                TempData["ToastMessage"] = "Buổi học không hợp lệ.";
                TempData["ToastType"] = "error";
                return await RenderAttendanceIndexAsync(await BuildAttendanceViewModelAsync(teacher, request.ClassId, 1, request.AttendanceDate));
            }

            if (request.Students == null || request.Students.Count == 0)
            {
                TempData["ToastMessage"] = "Không có học viên để điểm danh.";
                TempData["ToastType"] = "error";
                return await RenderAttendanceIndexAsync(await BuildAttendanceViewModelAsync(teacher, request.ClassId, request.SessionNumber, request.AttendanceDate));
            }

            var classBelongsToTeacher = await _context.Classes
                .AsNoTracking()
                .AnyAsync(c => c.TeacherId == teacher.Id && c.Id == selectedClassId);

            if (!classBelongsToTeacher)
            {
                TempData["ToastMessage"] = "Bạn không được phép điểm danh lớp này.";
                TempData["ToastType"] = "error";
                return await RenderAttendanceIndexAsync(await BuildAttendanceViewModelAsync(teacher, null, 1, request.AttendanceDate));
            }

            var classSession = await _context.ClassSessions
                .FirstOrDefaultAsync(cs =>
                    cs.ClassId == selectedClassId &&
                    cs.SessionNumber == request.SessionNumber);

            var now = DateTime.Now;
            var isNewSession = false;

            if (classSession == null)
            {
                classSession = new ClassSessions
                {
                    ClassId = selectedClassId,
                    SessionNumber = request.SessionNumber,
                    StudyDate = request.AttendanceDate,
                    IsAttendanceTaken = true,
                    IsLocked = false,
                    CreatedAt = now,
                    UpdatedAt = now
                };

                _context.ClassSessions.Add(classSession);
                await _context.SaveChangesAsync();
                isNewSession = true;
            }
            else
            {
                classSession.StudyDate = request.AttendanceDate;
                classSession.IsAttendanceTaken = true;
                classSession.UpdatedAt = now;
            }

            var studentIds = request.Students
                .Select(x => x.StudentId)
                .Distinct()
                .ToList();

            var validStudentIds = await _context.Enrollments
                .AsNoTracking()
                .Where(e => e.ClassId == selectedClassId && studentIds.Contains(e.StudentId))
                .Select(e => e.StudentId)
                .Distinct()
                .ToListAsync();

            var existingAttendances = validStudentIds.Count == 0
                ? new List<Attendances>()
                : await _context.Attendances
                    .Where(a => a.ClassSessionId == classSession.Id && validStudentIds.Contains(a.StudentId))
                    .ToListAsync();

            foreach (var item in request.Students.Where(x => validStudentIds.Contains(x.StudentId)))
            {
                var attendance = existingAttendances.FirstOrDefault(a =>
                    (item.AttendanceId.HasValue && a.Id == item.AttendanceId.Value) ||
                    a.StudentId == item.StudentId);

                if (attendance == null)
                {
                    attendance = new Attendances
                    {
                        ClassSessionId = classSession.Id,
                        StudentId = item.StudentId,
                        Status = MapAttendanceStatusToDb(item.Status),
                        Note = item.Note?.Trim() ?? "",
                        MarkedAt = now,
                        CreatedAt = now,
                        UpdatedAt = now
                    };

                    _context.Attendances.Add(attendance);
                }
                else
                {
                    attendance.Status = MapAttendanceStatusToDb(item.Status);
                    attendance.Note = item.Note?.Trim() ?? "";
                    attendance.MarkedAt = now;
                    attendance.UpdatedAt = now;
                }
            }

            await _context.SaveChangesAsync();
            await UpdateStudentAttendanceScoresAsync(selectedClassId);

            TempData["ToastMessage"] = isNewSession
                ? "Điểm danh lớp thành công."
                : "Cập nhật điểm danh thành công.";
            TempData["ToastType"] = "success";

            var courseDuration = await _context.Classes
                .AsNoTracking()
                .Where(c => c.Id == selectedClassId)
                .Join(
                    _context.Courses.AsNoTracking(),
                    classes => classes.CourseId,
                    course => course.Id,
                    (classes, course) => course.Duration)
                .FirstOrDefaultAsync();

            var nextSessionNumber = courseDuration > request.SessionNumber
                ? request.SessionNumber + 1
                : request.SessionNumber;

            return RedirectToAction(nameof(Index), new
            {
                classId = selectedClassId,
                sessionNumber = nextSessionNumber
            });
        }

        [HttpGet]
        public async Task<IActionResult> ExportTotalStats(long? classId)
        {
            var teacher = await GetCurrentTeacherAsync();
            if (teacher == null)
            {
                return RedirectToAction("Index", "Login");
            }

            var selectedClass = await GetExportClassRowAsync(teacher, classId);
            if (selectedClass == null)
            {
                TempData["ToastMessage"] = "Lớp học không hợp lệ.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index));
            }

            var rows = await BuildTotalStatsRowsAsync(selectedClass.ClassId);
            var content = BuildTotalStatsExcelContent(selectedClass, rows);
            var preamble = Encoding.UTF8.GetPreamble();
            var body = Encoding.UTF8.GetBytes(content);
            var bytes = preamble.Concat(body).ToArray();
            var fileName = BuildExcelFileName(selectedClass);

            return File(bytes, "application/vnd.ms-excel; charset=utf-8", fileName);
        }

        private async Task<AttendanceViewModel> BuildAttendanceViewModelAsync(Teachers teacher, long? classId, int? sessionNumber, DateOnly? attendanceDate)
        {
            var selectedDate = attendanceDate ?? DateOnly.FromDateTime(DateTime.Now);

            var classRows = await _context.Classes
                .AsNoTracking()
                .Where(classes => classes.TeacherId == teacher.Id)
                .Join(
                    _context.Courses.AsNoTracking(),
                    classes => classes.CourseId,
                    course => course.Id,
                    (classes, course) => new
                    {
                        ClassId = classes.Id,
                        classes.CourseId,
                        classes.ScheduleGroupId,
                        classes.ClassName,
                        classes.StartDate,
                        course.CourseName,
                        course.CourseCode,
                        course.Duration
                    })
                .OrderBy(x => x.ClassName)
                .ToListAsync();

            var classIds = classRows.Select(x => x.ClassId).ToList();

            var scheduleRows = classIds.Count == 0
                ? new List<AttendanceScheduleLookupRow>()
                : await _context.Classes
                    .AsNoTracking()
                    .Where(cs => classIds.Contains(cs.Id))
                    .Join(
                        _context.CourseSchedules.AsNoTracking(),
                        classes => classes.ScheduleGroupId,
                        courseSchedule => courseSchedule.ScheduleGroupId,
                        (classes, courseSchedule) => new AttendanceScheduleLookupRow
                        {
                            ClassId = classes.Id,
                            DayOfWeek = courseSchedule.DayOfWeek,
                            StartTime = courseSchedule.StartTime,
                            EndTime = courseSchedule.EndTime
                        })
                    .ToListAsync();

            var classSessions = classIds.Count == 0
                ? new List<ClassSessions>()
                : await _context.ClassSessions
                    .AsNoTracking()
                    .Where(cs => cs.ClassId.HasValue && classIds.Contains(cs.ClassId.Value))
                    .ToListAsync();

            var scheduleLookup = scheduleRows
                .GroupBy(x => x.ClassId)
                .ToDictionary(
                    g => g.Key,
                    g => g
                        .OrderBy(x => GetDayOrder(x.DayOfWeek))
                        .ThenBy(x => x.StartTime)
                        .ToList());

            var classes = classRows
                .Select(x => new AttendanceClassResponse
                {
                    ClassId = x.ClassId,
                    CourseId = x.CourseId,
                    ClassName = x.ClassName,
                    CourseName = x.CourseName,
                    CourseCode = x.CourseCode,
                    TeacherName = teacher.User.FullName,
                    ShiftSummary = BuildShiftSummary(scheduleLookup.GetValueOrDefault(x.ClassId, new List<AttendanceScheduleLookupRow>()))
                })
                .ToList();

            if (!classId.HasValue)
            {
                classId = classes.FirstOrDefault()?.ClassId;
            }

            if (classId.HasValue && !classes.Any(x => x.ClassId == classId.Value))
            {
                classId = classes.FirstOrDefault()?.ClassId;
            }

            var selectedClassRow = classRows.FirstOrDefault(x => classId.HasValue && x.ClassId == classId.Value);
            var selectedSchedules = selectedClassRow == null
                ? new List<AttendanceScheduleLookupRow>()
                : scheduleLookup.GetValueOrDefault(selectedClassRow.ClassId, new List<AttendanceScheduleLookupRow>());

            if (sessionNumber.HasValue && sessionNumber.Value <= 0)
            {
                sessionNumber = null;
            }

            var sessions = new List<AttendanceSessionResponse>();
            if (selectedClassRow != null && selectedClassRow.Duration > 0)
            {
                var sessionPlans = BuildSessionPlans(selectedClassRow.StartDate, selectedClassRow.Duration, selectedSchedules);

                foreach (var sessionPlan in sessionPlans)
                {
                    var index = sessionPlan.SessionNumber;
                    var mappedSchedule = sessionPlan.Schedule;

                    var existingClassSession = classSessions.FirstOrDefault(cs =>
                        cs.ClassId == selectedClassRow.ClassId &&
                        cs.SessionNumber == sessionPlan.SessionNumber);

                    sessions.Add(new AttendanceSessionResponse
                    {
                        SessionNumber = sessionPlan.SessionNumber,
                        StudyDate = sessionPlan.StudyDate,
                        SessionName = "Buổi " + index,
                        ScheduleText = mappedSchedule == null
                            ? "Chưa gán lịch"
                            : TranslateDayOfWeek(mappedSchedule.DayOfWeek) + " • " + mappedSchedule.StartTime.ToString("HH:mm") + " - " + mappedSchedule.EndTime.ToString("HH:mm"),
                        TimeText = mappedSchedule == null
                            ? "Chưa xác định"
                            : mappedSchedule.StartTime.ToString("HH:mm") + " - " + mappedSchedule.EndTime.ToString("HH:mm"),
                        ClassSessionId = existingClassSession?.Id,
                        IsAttendanceTaken = existingClassSession?.IsAttendanceTaken ?? false
                    });
                }
            }

            if (sessions.Count > 0 && (!sessionNumber.HasValue || !sessions.Any(x => x.SessionNumber == sessionNumber.Value)))
            {
                sessionNumber = sessions.FirstOrDefault(x => !x.IsAttendanceTaken)?.SessionNumber
                    ?? sessions.Last().SessionNumber;
            }

            sessionNumber ??= 1;

            var selectedSession = sessions.FirstOrDefault(x => x.SessionNumber == sessionNumber.Value);
            selectedDate = selectedSession?.StudyDate ?? selectedDate;
            var selectedClassSession = selectedSession?.ClassSessionId.HasValue == true
                ? classSessions.FirstOrDefault(cs => cs.Id == selectedSession.ClassSessionId.Value)
                : null;

            var attendanceLookup = selectedClassSession == null
                ? new Dictionary<long, Attendances>()
                : await _context.Attendances
                    .AsNoTracking()
                    .Where(a => a.ClassSessionId == selectedClassSession.Id)
                    .ToDictionaryAsync(a => a.StudentId, a => a);

            var students = new List<AttendanceStudentResponse>();
            if (selectedClassRow != null)
            {
                var studentRows = await _context.Enrollments
                    .AsNoTracking()
                    .Where(e => e.ClassId == selectedClassRow.ClassId)
                    .Join(
                        _context.Students.AsNoTracking().Include(s => s.User),
                        enrollment => enrollment.StudentId,
                        student => student.Id,
                        (enrollment, student) => new
                        {
                            StudentId = student.Id,
                            StudentName = student.User.FullName
                        })
                    .OrderBy(x => x.StudentName)
                    .ToListAsync();

                students = studentRows
                    .Select(studentRow =>
                    {
                        attendanceLookup.TryGetValue(studentRow.StudentId, out var attendance);

                        return new AttendanceStudentResponse
                        {
                            AttendanceId = attendance?.Id,
                            StudentId = studentRow.StudentId,
                            StudentName = studentRow.StudentName,
                            DefaultStatus = MapAttendanceStatusToView(attendance?.Status),
                            Note = attendance?.Note ?? ""
                        };
                    })
                    .ToList();
            }

            var summary = new AttendanceSummaryResponse
            {
                TotalStudents = students.Count,
                PresentStudents = students.Count(x => x.DefaultStatus == "CM"),
                LateStudents = students.Count(x => x.DefaultStatus == "M"),
                ExcusedStudents = students.Count(x => x.DefaultStatus == "CP"),
                AbsentStudents = students.Count(x => x.DefaultStatus == "KP")
            };

            var selectedClass = new AttendanceSelectedClassResponse();
            if (selectedClassRow != null)
            {
                selectedClass = new AttendanceSelectedClassResponse
                {
                    ClassId = selectedClassRow.ClassId,
                    ClassName = selectedClassRow.ClassName,
                    CourseName = selectedClassRow.CourseName,
                    CourseCode = selectedClassRow.CourseCode,
                    TeacherName = teacher.User.FullName,
                    ScheduleText = selectedSession?.TimeText ?? "Chưa xác định",
                    SessionName = selectedSession?.SessionName ?? "Chưa chọn"
                };
            }

            return new AttendanceViewModel
            {
                Filter = new AttendanceFilterResponse
                {
                    ClassId = classId,
                    SessionNumber = sessionNumber.Value,
                    AttendanceDate = selectedDate
                },
                SelectedClass = selectedClass,
                Classes = classes,
                Sessions = sessions,
                Students = students,
                Summary = summary
            };
        }

        private async Task<AttendanceExportClassRow?> GetExportClassRowAsync(Teachers teacher, long? classId)
        {
            var query = _context.Classes
                .AsNoTracking()
                .Where(classes => classes.TeacherId == teacher.Id)
                .Join(
                    _context.Courses.AsNoTracking(),
                    classes => classes.CourseId,
                    course => course.Id,
                    (classes, course) => new AttendanceExportClassRow
                    {
                        ClassId = classes.Id,
                        ClassName = classes.ClassName,
                        CourseName = course.CourseName,
                        CourseCode = course.CourseCode
                    });

            if (classId.HasValue)
            {
                query = query.Where(x => x.ClassId == classId.Value);
            }

            return await query
                .OrderBy(x => x.ClassName)
                .FirstOrDefaultAsync();
        }

        private async Task<IActionResult> RenderAttendanceIndexAsync(AttendanceViewModel model)
        {
            var totalStatsRows = await BuildTotalStatsRowsAsync(model.Filter.ClassId);
            var exportUrl = Url.Action(nameof(ExportTotalStats), new { classId = model.Filter.ClassId }) ?? "";
            var viewEngine = HttpContext.RequestServices.GetService(typeof(ICompositeViewEngine)) as ICompositeViewEngine;

            if (viewEngine == null)
            {
                return View("Index", model);
            }

            var html = await TryRenderViewWithLayoutToStringAsync(viewEngine, "Index", model);
            if (string.IsNullOrWhiteSpace(html))
            {
                return View("Index", model);
            }

            html = InjectBeforeClosingBody(html, BuildTotalStatsScript(totalStatsRows, exportUrl));
            return Content(html, "text/html; charset=utf-8");
        }

        private async Task<string?> TryRenderViewWithLayoutToStringAsync(ICompositeViewEngine viewEngine, string viewName, AttendanceViewModel model)
        {
            ViewData.Model = model;

            using var writer = new StringWriter(CultureInfo.InvariantCulture);
            var viewResult = viewEngine.FindView(ControllerContext, viewName, true);
            if (!viewResult.Success)
            {
                return null;
            }

            var viewContext = new ViewContext(
                ControllerContext,
                viewResult.View,
                ViewData,
                TempData,
                writer,
                new HtmlHelperOptions());

            await viewResult.View.RenderAsync(viewContext);
            return writer.ToString();
        }

        private async Task<List<AttendanceTotalStatsRow>> BuildTotalStatsRowsAsync(long? classId)
        {
            if (!classId.HasValue)
            {
                return new List<AttendanceTotalStatsRow>();
            }

            var studentRows = await _context.Enrollments
                .AsNoTracking()
                .Where(e => e.ClassId == classId.Value)
                .Join(
                    _context.Students.AsNoTracking().Include(s => s.User),
                    enrollment => enrollment.StudentId,
                    student => student.Id,
                    (enrollment, student) => new
                    {
                        StudentId = student.Id,
                        StudentName = student.User.FullName
                    })
                .OrderBy(x => x.StudentName)
                .ToListAsync();

            if (studentRows.Count == 0)
            {
                return new List<AttendanceTotalStatsRow>();
            }

            var classSessionRows = await _context.ClassSessions
                .AsNoTracking()
                .Where(cs => cs.ClassId == classId.Value)
                .Select(cs => new
                {
                    cs.Id,
                    cs.IsAttendanceTaken
                })
                .ToListAsync();

            var classSessionIds = classSessionRows
                .Select(x => x.Id)
                .ToList();

            var attendanceRows = classSessionIds.Count == 0
                ? new List<AttendanceTotalAttendanceRow>()
                : await _context.Attendances
                    .AsNoTracking()
                    .Where(a => classSessionIds.Contains(a.ClassSessionId))
                    .Select(a => new AttendanceTotalAttendanceRow
                    {
                        Id = a.Id,
                        ClassSessionId = a.ClassSessionId,
                        StudentId = a.StudentId,
                        Status = a.Status,
                        MarkedAt = a.MarkedAt,
                        UpdatedAt = a.UpdatedAt
                    })
                    .ToListAsync();

            var attendanceSessionIds = attendanceRows
                .Select(x => x.ClassSessionId)
                .Distinct()
                .ToHashSet();

            var takenSessionIds = classSessionRows
                .Where(x => x.IsAttendanceTaken || attendanceSessionIds.Contains(x.Id))
                .Select(x => x.Id)
                .ToHashSet();

            var takenSessionCount = takenSessionIds.Count;
            if (takenSessionCount == 0)
            {
                return studentRows
                    .Select(student => new AttendanceTotalStatsRow
                    {
                        StudentId = student.StudentId,
                        StudentCode = "SV" + student.StudentId.ToString("0000", CultureInfo.InvariantCulture),
                        StudentName = student.StudentName,
                        TakenSessionCount = 0,
                        PresentCount = 0,
                        LateCount = 0,
                        ExcusedCount = 0,
                        AbsentCount = 0,
                        DeductionScore = 0m,
                        AttendanceScore = 10m,
                        DeductionText = "0",
                        ScoreText = "",
                        Note = "Chưa có buổi nào được điểm danh."
                    })
                    .ToList();
            }

            var attendanceLookup = attendanceRows
                .Where(x => takenSessionIds.Contains(x.ClassSessionId))
                .GroupBy(x => new { x.StudentId, x.ClassSessionId })
                .Select(g => g
                    .OrderByDescending(x => x.MarkedAt)
                    .ThenByDescending(x => x.UpdatedAt ?? DateTime.MinValue)
                    .ThenByDescending(x => x.Id)
                    .First())
                .GroupBy(x => x.StudentId)
                .ToDictionary(g => g.Key, g => g.ToList());

            return studentRows
                .Select(student =>
                {
                    attendanceLookup.TryGetValue(student.StudentId, out var studentAttendances);
                    studentAttendances ??= new List<AttendanceTotalAttendanceRow>();

                    var lateCount = studentAttendances.Count(x => MapAttendanceStatusToView(x.Status) == "M");
                    var excusedCount = studentAttendances.Count(x => MapAttendanceStatusToView(x.Status) == "CP");
                    var absentCount = studentAttendances.Count(x => MapAttendanceStatusToView(x.Status) == "KP");
                    var presentCount = Math.Max(takenSessionCount - lateCount - excusedCount - absentCount, 0);
                    var deduction = lateCount * 0.25m + excusedCount * 0.5m + absentCount;
                    var score = Math.Max(0m, 10m - deduction);

                    return new AttendanceTotalStatsRow
                    {
                        StudentId = student.StudentId,
                        StudentCode = "SV" + student.StudentId.ToString("0000", CultureInfo.InvariantCulture),
                        StudentName = student.StudentName,
                        TakenSessionCount = takenSessionCount,
                        PresentCount = presentCount,
                        LateCount = lateCount,
                        ExcusedCount = excusedCount,
                        AbsentCount = absentCount,
                        DeductionScore = deduction,
                        AttendanceScore = score,
                        DeductionText = FormatAttendanceScore(deduction),
                        ScoreText = FormatAttendanceScore(score),
                        Note = BuildTotalStatsNote(takenSessionCount, presentCount, lateCount, excusedCount, absentCount)
                    };
                })
                .ToList();
        }

        private async Task UpdateStudentAttendanceScoresAsync(long classId)
        {
            var rows = await BuildTotalStatsRowsAsync(classId);
            if (rows.Count == 0)
            {
                return;
            }

            var studentIds = rows
                .Select(x => x.StudentId)
                .Distinct()
                .ToList();

            var existingScores = await _context.StudentAttendanceScores
                .Where(x => x.ClassId == classId && studentIds.Contains(x.StudentId))
                .ToListAsync();

            var scoreLookup = existingScores.ToDictionary(x => x.StudentId);
            var now = DateTime.Now;

            foreach (var row in rows)
            {
                if (!scoreLookup.TryGetValue(row.StudentId, out var attendanceScore))
                {
                    attendanceScore = new StudentAttendanceScores
                    {
                        StudentId = row.StudentId,
                        ClassId = classId,
                        MinimumRequiredScore = MinimumRequiredAttendanceScore,
                        CreatedAt = now
                    };

                    _context.StudentAttendanceScores.Add(attendanceScore);
                    scoreLookup[row.StudentId] = attendanceScore;
                }

                var minimumRequiredScore = attendanceScore.MinimumRequiredScore > 0
                    ? attendanceScore.MinimumRequiredScore
                    : MinimumRequiredAttendanceScore;
                var isBlocked = row.AttendanceScore < minimumRequiredScore;

                attendanceScore.TotalSessions = row.TakenSessionCount;
                attendanceScore.PresentCount = row.PresentCount;
                attendanceScore.LateCount = row.LateCount;
                attendanceScore.ExcusedAbsentCount = row.ExcusedCount;
                attendanceScore.UnexcusedAbsentCount = row.AbsentCount;
                attendanceScore.DeductionScore = row.DeductionScore;
                attendanceScore.AttendanceScore = row.AttendanceScore;
                attendanceScore.MinimumRequiredScore = minimumRequiredScore;
                attendanceScore.IsStudyBlocked = isBlocked;
                attendanceScore.BlockReason = isBlocked
                    ? "Diem chuyen can duoi muc cho phep."
                    : "";
                attendanceScore.BlockedAt = isBlocked ? now : null;
                attendanceScore.CalculatedAt = now;
                attendanceScore.UpdatedAt = now;
            }

            await _context.SaveChangesAsync();
        }

        private static string BuildTotalStatsExcelContent(AttendanceExportClassRow selectedClass, List<AttendanceTotalStatsRow> rows)
        {
            var takenSessionCount = rows.FirstOrDefault()?.TakenSessionCount ?? 0;
            var builder = new StringBuilder();

            builder.AppendLine("<!doctype html>");
            builder.AppendLine("<html>");
            builder.AppendLine("<head>");
            builder.AppendLine("<meta charset=\"utf-8\" />");
            builder.AppendLine("<style>");
            builder.AppendLine("table { border-collapse: collapse; font-family: Arial, sans-serif; font-size: 12px; }");
            builder.AppendLine("th, td { border: 1px solid #94a3b8; padding: 6px 8px; }");
            builder.AppendLine("th { background: #e2e8f0; font-weight: 700; }");
            builder.AppendLine(".title { font-size: 18px; font-weight: 700; text-align: center; }");
            builder.AppendLine(".meta { font-weight: 600; }");
            builder.AppendLine(".number { text-align: center; }");
            builder.AppendLine("</style>");
            builder.AppendLine("</head>");
            builder.AppendLine("<body>");
            builder.AppendLine("<table>");
            builder.AppendLine("<tr><th colspan=\"11\" class=\"title\">Thống kê tổng điểm danh</th></tr>");
            builder.AppendLine("<tr><td colspan=\"11\" class=\"meta\">Lớp: " + HtmlEncode(selectedClass.ClassName) + " (" + HtmlEncode(selectedClass.CourseCode) + ")</td></tr>");
            builder.AppendLine("<tr><td colspan=\"11\" class=\"meta\">Khóa học: " + HtmlEncode(selectedClass.CourseName) + "</td></tr>");
            builder.AppendLine("<tr><td colspan=\"11\" class=\"meta\">Số buổi đã điểm danh: " + takenSessionCount.ToString(CultureInfo.InvariantCulture) + "</td></tr>");
            builder.AppendLine("<tr><td colspan=\"11\">Barem: Có mặt không trừ điểm; muộn trừ 0.25; có phép trừ 0.5; vắng trừ 1. Điểm = 10 - tổng điểm trừ.</td></tr>");
            builder.AppendLine("<tr>");
            builder.AppendLine("<th>TT</th>");
            builder.AppendLine("<th>Họ tên</th>");
            builder.AppendLine("<th>Mã SV</th>");
            builder.AppendLine("<th>Số buổi</th>");
            builder.AppendLine("<th>Có mặt</th>");
            builder.AppendLine("<th>Muộn</th>");
            builder.AppendLine("<th>Có phép</th>");
            builder.AppendLine("<th>Vắng</th>");
            builder.AppendLine("<th>Điểm trừ</th>");
            builder.AppendLine("<th>Điểm</th>");
            builder.AppendLine("<th>Nhận xét</th>");
            builder.AppendLine("</tr>");

            for (var index = 0; index < rows.Count; index++)
            {
                var row = rows[index];

                builder.AppendLine("<tr>");
                builder.AppendLine("<td class=\"number\">" + (index + 1).ToString(CultureInfo.InvariantCulture) + "</td>");
                builder.AppendLine("<td>" + HtmlEncode(row.StudentName) + "</td>");
                builder.AppendLine("<td style='mso-number-format:\"\\@\";'>" + HtmlEncode(row.StudentCode) + "</td>");
                builder.AppendLine("<td class=\"number\">" + row.TakenSessionCount.ToString(CultureInfo.InvariantCulture) + "</td>");
                builder.AppendLine("<td class=\"number\">" + row.PresentCount.ToString(CultureInfo.InvariantCulture) + "</td>");
                builder.AppendLine("<td class=\"number\">" + row.LateCount.ToString(CultureInfo.InvariantCulture) + "</td>");
                builder.AppendLine("<td class=\"number\">" + row.ExcusedCount.ToString(CultureInfo.InvariantCulture) + "</td>");
                builder.AppendLine("<td class=\"number\">" + row.AbsentCount.ToString(CultureInfo.InvariantCulture) + "</td>");
                builder.AppendLine("<td class=\"number\">" + HtmlEncode(row.DeductionText) + "</td>");
                builder.AppendLine("<td class=\"number\">" + HtmlEncode(row.ScoreText) + "</td>");
                builder.AppendLine("<td>" + HtmlEncode(row.Note) + "</td>");
                builder.AppendLine("</tr>");
            }

            builder.AppendLine("</table>");
            builder.AppendLine("</body>");
            builder.AppendLine("</html>");

            return builder.ToString();
        }

        private static string BuildExcelFileName(AttendanceExportClassRow selectedClass)
        {
            var rawFileName = "Thong-ke-diem-danh-" + selectedClass.CourseCode + "-" + selectedClass.ClassName + ".xls";
            var invalidChars = Path.GetInvalidFileNameChars();
            var fileName = new string(rawFileName
                .Select(ch => invalidChars.Contains(ch) ? '-' : ch)
                .ToArray());

            return fileName.Replace(" ", "-");
        }

        private static string HtmlEncode(string? value)
        {
            return WebUtility.HtmlEncode(value ?? "");
        }

        private static string BuildTotalStatsNote(int takenSessionCount, int presentCount, int lateCount, int excusedCount, int absentCount)
        {
            return $"{takenSessionCount} buổi đã điểm danh: Có mặt {presentCount}, muộn {lateCount}, có phép {excusedCount}, vắng {absentCount}.";
        }

        private static string FormatAttendanceScore(decimal score)
        {
            return score == decimal.Truncate(score)
                ? score.ToString("0", CultureInfo.InvariantCulture)
                : score.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static string InjectBeforeClosingBody(string html, string script)
        {
            var bodyIndex = html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
            return bodyIndex >= 0
                ? html.Insert(bodyIndex, script)
                : html + script;
        }

        private static string BuildTotalStatsScript(List<AttendanceTotalStatsRow> rows, string exportUrl)
        {
            var json = JsonSerializer.Serialize(rows);
            var exportUrlJson = JsonSerializer.Serialize(exportUrl);

            return @"
<script>
(function () {
    const totalStatsRows = " + json + @";
    const exportUrl = " + exportUrlJson + @";
    const panel = document.getElementById('attendanceTotalStatsPanel');
    if (!panel) {
        return;
    }

    const body = panel.querySelector('tbody');
    if (!body) {
        return;
    }

    const exportButton = Array.from(panel.querySelectorAll('button')).find(function (button) {
        return (button.textContent || '').toLowerCase().includes('excel');
    });

    if (exportButton && exportUrl) {
        exportButton.addEventListener('click', function () {
            window.location.href = exportUrl;
        });
    }

    function appendCell(row, className, value) {
        const cell = document.createElement('td');
        cell.className = className;
        cell.textContent = value ?? '';
        row.appendChild(cell);
        return cell;
    }

    function updateSummary() {
        const summary = panel.querySelector('.border-b p');
        if (!summary) {
            return;
        }

        const takenSessions = totalStatsRows.length > 0 ? (totalStatsRows[0].TakenSessionCount || 0) : 0;
        const classText = (summary.textContent || '').split('•')[0].trim();
        summary.textContent = classText + ' • ' + totalStatsRows.length + ' học viên • ' + takenSessions + ' buổi đã điểm danh';
    }

    function renderRows() {
        if (!Array.isArray(totalStatsRows) || totalStatsRows.length === 0) {
            return;
        }

        body.textContent = '';

        totalStatsRows.forEach(function (item, index) {
            const row = document.createElement('tr');
            row.className = 'bg-white hover:bg-slate-50';

            appendCell(row, 'border border-slate-200 px-2 py-2 text-slate-500', index + 1);
            appendCell(row, 'border border-slate-200 px-3 py-2 font-medium text-slate-800', item.StudentName);
            appendCell(row, 'border border-slate-200 px-3 py-2 text-slate-700', item.StudentCode);
            appendCell(row, 'border border-slate-200 px-3 py-2 text-slate-600', item.Note);
            appendCell(row, 'border border-slate-200 px-2 py-2 text-center text-primary-700', item.LateCount > 0 ? item.LateCount : '');
            appendCell(row, 'border border-slate-200 px-2 py-2 text-center text-amber-700', item.ExcusedCount > 0 ? item.ExcusedCount : '');
            appendCell(row, 'border border-slate-200 px-2 py-2 text-center text-rose-700', item.AbsentCount > 0 ? item.AbsentCount : '');

            const scoreCell = appendCell(row, 'border border-slate-200 px-2 py-1.5 text-center', '');
            const scoreInput = document.createElement('input');
            scoreInput.type = 'text';
            scoreInput.readOnly = true;
            scoreInput.value = item.ScoreText || '';
            scoreInput.title = 'Điểm trừ: ' + (item.DeductionText || '0');
            scoreInput.className = 'h-8 w-16 border border-slate-400 bg-yellow-50 px-2 text-center text-[12px] text-slate-800 outline-none';
            scoreCell.appendChild(scoreInput);

            const actionCell = appendCell(row, 'border border-slate-200 px-2 py-2', '');
            const button = document.createElement('button');
            button.type = 'button';
            button.className = 'inline-flex items-center gap-1 text-[12px] font-semibold text-slate-600 hover:text-primary-700';
            button.title = item.Note || '';

            const icon = document.createElement('span');
            icon.className = 'text-primary-700';
            icon.textContent = '✎';

            const text = document.createElement('span');
            text.textContent = 'Xem chi tiết';

            button.appendChild(icon);
            button.appendChild(text);
            actionCell.appendChild(button);
            body.appendChild(row);
        });

        updateSummary();
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', renderRows);
    } else {
        renderRows();
    }
})();
</script>";
        }

        private async Task<Teachers?> GetCurrentTeacherAsync()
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

            var teacher = await _context.Teachers
                .AsNoTracking()
                .Include(t => t.User)
                .FirstOrDefaultAsync(t => t.UserId == teacherUserId);

            if (teacher == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy thông tin giáo viên.";
                TempData["ToastType"] = "error";
                return null;
            }

            return teacher;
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

        private static string BuildShiftSummary(List<AttendanceScheduleLookupRow> schedules)
        {
            if (schedules == null || schedules.Count == 0)
            {
                return "Chưa gán lịch";
            }

            var firstSchedule = schedules
                .OrderBy(x => GetDayOrder(x.DayOfWeek))
                .ThenBy(x => x.StartTime)
                .First();

            return TranslateDayOfWeek(firstSchedule.DayOfWeek) + " • " + firstSchedule.StartTime.ToString("HH:mm") + " - " + firstSchedule.EndTime.ToString("HH:mm");
        }

        private static List<AttendanceSessionPlan> BuildSessionPlans(DateOnly startDate, int duration, List<AttendanceScheduleLookupRow> schedules)
        {
            var plans = new List<AttendanceSessionPlan>();
            if (duration <= 0)
            {
                return plans;
            }

            if (schedules == null || schedules.Count == 0)
            {
                for (var index = 1; index <= duration; index++)
                {
                    plans.Add(new AttendanceSessionPlan
                    {
                        SessionNumber = index,
                        StudyDate = startDate.AddDays(index - 1)
                    });
                }

                return plans;
            }

            var cursors = schedules
                .Select(schedule => new AttendanceScheduleCursor
                {
                    Schedule = schedule,
                    NextDate = GetFirstDateOnOrAfter(startDate, GetDayOfWeekValue(schedule.DayOfWeek))
                })
                .ToList();

            for (var sessionNumber = 1; sessionNumber <= duration; sessionNumber++)
            {
                var nextCursor = cursors
                    .OrderBy(cursor => cursor.NextDate)
                    .ThenBy(cursor => cursor.Schedule.StartTime)
                    .First();

                plans.Add(new AttendanceSessionPlan
                {
                    SessionNumber = sessionNumber,
                    StudyDate = nextCursor.NextDate,
                    Schedule = nextCursor.Schedule
                });

                nextCursor.NextDate = nextCursor.NextDate.AddDays(7);
            }

            return plans;
        }

        private static DateOnly GetFirstDateOnOrAfter(DateOnly startDate, DayOfWeek dayOfWeek)
        {
            var daysToAdd = ((int)dayOfWeek - (int)startDate.DayOfWeek + 7) % 7;
            return startDate.AddDays(daysToAdd);
        }

        private static DayOfWeek GetDayOfWeekValue(string dayOfWeek)
        {
            return dayOfWeek switch
            {
                "Monday" => DayOfWeek.Monday,
                "Tuesday" => DayOfWeek.Tuesday,
                "Wednesday" => DayOfWeek.Wednesday,
                "Thursday" => DayOfWeek.Thursday,
                "Friday" => DayOfWeek.Friday,
                "Saturday" => DayOfWeek.Saturday,
                "Sunday" => DayOfWeek.Sunday,
                _ => DayOfWeek.Monday
            };
        }

        private static string MapAttendanceStatusToDb(string? status)
        {
            return status switch
            {
                "CM" => "Present",
                "M" => "Late",
                "CP" => "Excused",
                "KP" => "Absent",
                "Present" => "Present",
                "Late" => "Late",
                "Excused" => "Excused",
                "Absent" => "Absent",
                _ => "Present"
            };
        }

        private static string MapAttendanceStatusToView(string? status)
        {
            return status switch
            {
                "Present" => "CM",
                "Late" => "M",
                "Excused" => "CP",
                "Absent" => "KP",
                "CM" => "CM",
                "M" => "M",
                "CP" => "CP",
                "KP" => "KP",
                _ => "CM"
            };
        }

        private sealed class AttendanceScheduleLookupRow
        {
            public long ClassId { get; set; }
            public string DayOfWeek { get; set; } = "";
            public TimeOnly StartTime { get; set; }
            public TimeOnly EndTime { get; set; }
        }

        private sealed class AttendanceSessionPlan
        {
            public int SessionNumber { get; set; }
            public DateOnly StudyDate { get; set; }
            public AttendanceScheduleLookupRow? Schedule { get; set; }
        }

        private sealed class AttendanceScheduleCursor
        {
            public AttendanceScheduleLookupRow Schedule { get; set; } = null!;
            public DateOnly NextDate { get; set; }
        }

        private sealed class AttendanceExportClassRow
        {
            public long ClassId { get; set; }
            public string ClassName { get; set; } = "";
            public string CourseName { get; set; } = "";
            public string CourseCode { get; set; } = "";
        }

        private sealed class AttendanceTotalAttendanceRow
        {
            public long Id { get; set; }
            public long ClassSessionId { get; set; }
            public long StudentId { get; set; }
            public string Status { get; set; } = "";
            public DateTime MarkedAt { get; set; }
            public DateTime? UpdatedAt { get; set; }
        }

        private sealed class AttendanceTotalStatsRow
        {
            public long StudentId { get; set; }
            public string StudentCode { get; set; } = "";
            public string StudentName { get; set; } = "";
            public int TakenSessionCount { get; set; }
            public int PresentCount { get; set; }
            public int LateCount { get; set; }
            public int ExcusedCount { get; set; }
            public int AbsentCount { get; set; }
            public decimal DeductionScore { get; set; }
            public decimal AttendanceScore { get; set; }
            public string DeductionText { get; set; } = "";
            public string ScoreText { get; set; } = "";
            public string Note { get; set; } = "";
        }

    }
}
