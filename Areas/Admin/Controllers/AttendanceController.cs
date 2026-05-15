using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Admin.Models.Attendance;
using TTTA.Models;

namespace TTTA.Areas.Admin.Controllers
{
    [Area("Admin")]
    public class AttendanceController : Controller
    {
        private readonly DataContext _context;

        public AttendanceController(DataContext dataContext)
        {
            _context = dataContext;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            DateOnly? attendanceDate,
            string? teacherSearch,
            long? teacherId,
            long? classId,
            string? teacherStatus)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            var model = await BuildAttendanceIndexViewModelAsync(
                attendanceDate,
                teacherSearch,
                teacherId,
                classId,
                teacherStatus);

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> StudentSessions(
            DateOnly? attendanceDate,
            long? classId,
            long? classSessionId,
            string? studentSearch,
            string? studentStatus)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            var model = await BuildStudentAttendanceSessionsViewModelAsync(
                attendanceDate,
                classId,
                classSessionId,
                studentSearch,
                studentStatus);

            return View(model);
        }

        private async Task<AttendanceIndexViewModel> BuildAttendanceIndexViewModelAsync(
            DateOnly? attendanceDate,
            string? teacherSearch,
            long? teacherId,
            long? classId,
            string? teacherStatus)
        {
            var selectedDate = attendanceDate ?? DateOnly.FromDateTime(DateTime.Now);
            var dayStart = selectedDate.ToDateTime(TimeOnly.MinValue);
            var dayEnd = dayStart.AddDays(1);

            teacherSearch = NormalizeText(teacherSearch);
            teacherStatus = NormalizeText(teacherStatus);

            // Read teacher attendance rows first and filter by actual logged timestamps.
            // This avoids querying StudyDate directly, which is the source of the SQL conversion error.
            var teacherAttendanceBaseRows = await LoadTeacherAttendancesByDateAsync(dayStart, dayEnd);

            var classSessionIds = teacherAttendanceBaseRows
                .Select(x => x.ClassSessionId)
                .Distinct()
                .ToList();

            var classSessionLookup = classSessionIds.Count == 0
                ? new Dictionary<long, (long ClassId, int SessionNumber)>()
                : (await _context.ClassSessions
                    .AsNoTracking()
                    .Where(x => classSessionIds.Contains(x.Id) && x.ClassId.HasValue)
                    .Select(x => new
                    {
                        x.Id,
                        ClassId = x.ClassId!.Value,
                        x.SessionNumber
                    })
                    .ToListAsync())
                    .ToDictionary(x => x.Id, x => (x.ClassId, x.SessionNumber));

            var teacherAttendanceRows = teacherAttendanceBaseRows
                .Where(x => classSessionLookup.ContainsKey(x.ClassSessionId))
                .Select(x => new
                {
                    TeacherAttendance = x,
                    ClassSessionId = x.ClassSessionId,
                    ClassId = classSessionLookup[x.ClassSessionId].ClassId,
                    SessionNumber = classSessionLookup[x.ClassSessionId].SessionNumber
                })
                .ToList();

            var classIds = teacherAttendanceRows
                .Select(x => x.ClassId)
                .Distinct()
                .ToList();

            var teacherIds = teacherAttendanceRows
                .Select(x => x.TeacherAttendance.TeacherId)
                .Distinct()
                .ToList();

            var classLookup = classIds.Count == 0
                ? new Dictionary<long, Classes>()
                : await _context.Classes
                    .AsNoTracking()
                    .Where(x => classIds.Contains(x.Id))
                    .ToDictionaryAsync(x => x.Id, x => x);

            var teacherLookup = teacherIds.Count == 0
                ? new Dictionary<long, Teachers>()
                : await _context.Teachers
                    .AsNoTracking()
                    .Include(x => x.User)
                    .Where(x => teacherIds.Contains(x.Id))
                    .ToDictionaryAsync(x => x.Id, x => x);

            var courseIds = classLookup.Values
                .Select(x => x.CourseId)
                .Distinct()
                .ToList();

            var roomIds = classLookup.Values
                .Select(x => x.RoomId)
                .Distinct()
                .ToList();

            var courseLookup = courseIds.Count == 0
                ? new Dictionary<long, Courses>()
                : await _context.Courses
                    .AsNoTracking()
                    .Where(x => courseIds.Contains(x.Id))
                    .ToDictionaryAsync(x => x.Id, x => x);

            var roomLookup = roomIds.Count == 0
                ? new Dictionary<long, Rooms>()
                : await _context.Rooms
                    .AsNoTracking()
                    .Where(x => roomIds.Contains(x.Id))
                    .ToDictionaryAsync(x => x.Id, x => x);

            var scheduleLookup = classIds.Count == 0
                ? new Dictionary<long, string>()
                : await _context.Classes
                    .AsNoTracking()
                    .Where(x => classIds.Contains(x.Id))
                    .Join(
                        _context.CourseSchedules.AsNoTracking(),
                        classes => classes.ScheduleGroupId,
                        courseSchedule => courseSchedule.ScheduleGroupId,
                        (classes, courseSchedule) => new
                        {
                            ClassId = classes.Id,
                            courseSchedule.DayOfWeek,
                            courseSchedule.StartTime,
                            courseSchedule.EndTime
                        })
                    .ToListAsync()
                    .ContinueWith(task =>
                    {
                        return task.Result
                            .GroupBy(x => x.ClassId)
                            .ToDictionary(
                                g => g.Key,
                                g =>
                                {
                                    var first = g
                                        .OrderBy(x => GetDayOrder(x.DayOfWeek))
                                        .ThenBy(x => x.StartTime)
                                        .First();

                                    return TranslateDayOfWeek(first.DayOfWeek) + " • " +
                                           first.StartTime.ToString("HH:mm") + " - " +
                                           first.EndTime.ToString("HH:mm");
                                });
                    });

            var items = teacherAttendanceRows
                .Select(x =>
                {
                    classLookup.TryGetValue(x.ClassId, out var currentClass);
                    teacherLookup.TryGetValue(x.TeacherAttendance.TeacherId, out var currentTeacher);

                    if (currentClass == null || currentTeacher == null)
                    {
                        return null;
                    }

                    courseLookup.TryGetValue(currentClass.CourseId, out var course);
                    roomLookup.TryGetValue(currentClass.RoomId, out var room);

                    return new AttendanceTeacherReponse
                    {
                        TeacherId = currentTeacher.Id,
                        ClassId = x.ClassId,
                        ClassSessionId = x.ClassSessionId,
                        TeacherName = currentTeacher.User?.FullName ?? "Chua cap nhat giao vien",
                        TeacherAvatar = currentTeacher.User?.Avatar,
                        Specialization = currentTeacher.Specialization ?? string.Empty,
                        ClassName = currentClass.ClassName,
                        CourseName = course?.CourseName ?? "Chua cap nhat khoa hoc",
                        CourseCode = course?.CourseCode ?? "N/A",
                        RoomName = room?.RoomName ?? "Chua cap nhat phong",
                        RoomCode = room?.RoomCode ?? "N/A",
                        SessionNumber = x.SessionNumber,
                        ScheduleText = scheduleLookup.GetValueOrDefault(x.ClassId, "Chua xep lich"),
                        Status = NormalizeTeacherAttendanceStatus(x.TeacherAttendance.Status),
                        CheckInAtText = x.TeacherAttendance.CheckInAt != default
                            ? x.TeacherAttendance.CheckInAt.ToString("HH:mm:ss")
                            : "Chua cham cong vao",
                        CheckOutAtText = x.TeacherAttendance.CheckOutAt.HasValue
                            ? x.TeacherAttendance.CheckOutAt.Value.ToString("HH:mm:ss")
                            : "Chua cham cong ra",
                        AttendanceStatusText = BuildTeacherAttendanceNote(x.TeacherAttendance)
                    };
                })
                .Where(x => x != null)
                .Cast<AttendanceTeacherReponse>()
                .OrderBy(x => x.ClassName)
                .ThenBy(x => x.TeacherName)
                .ToList();

            var filteredItems = items.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(teacherSearch))
            {
                filteredItems = filteredItems.Where(x =>
                    x.TeacherName.Contains(teacherSearch, StringComparison.OrdinalIgnoreCase) ||
                    x.ClassName.Contains(teacherSearch, StringComparison.OrdinalIgnoreCase) ||
                    x.CourseName.Contains(teacherSearch, StringComparison.OrdinalIgnoreCase) ||
                    x.CourseCode.Contains(teacherSearch, StringComparison.OrdinalIgnoreCase) ||
                    x.RoomName.Contains(teacherSearch, StringComparison.OrdinalIgnoreCase));
            }

            if (teacherId.HasValue)
            {
                filteredItems = filteredItems.Where(x => x.TeacherId == teacherId.Value);
            }

            if (classId.HasValue)
            {
                filteredItems = filteredItems.Where(x => x.ClassId == classId.Value);
            }

            if (!string.IsNullOrWhiteSpace(teacherStatus))
            {
                filteredItems = filteredItems.Where(x => x.Status == teacherStatus);
            }

            return new AttendanceIndexViewModel
            {
                TeacherFilter = new AttendanceFilterReponse
                {
                    Search = teacherSearch,
                    TeacherId = teacherId,
                    ClassId = classId,
                    Status = teacherStatus,
                    AttendanceDate = selectedDate
                },
                Summary = new AttendanceSummaryReponse
                {
                    TotalClasses = items.Count,
                    SubmittedClasses = items.Count(x => x.Status == "CheckedIn"),
                    PendingClasses = items.Count(x => x.Status == "NotMarked" || x.Status == "Absent"),
                    SubmittedTeachers = items.Count(x => x.Status == "Completed")
                },
                TeacherAttendances = filteredItems.ToList(),
                ClassAttendances = new List<AttendanceClassReponse>(),
                TeacherOptions = items
                    .Where(x => x.TeacherId.HasValue)
                    .GroupBy(x => x.TeacherId!.Value)
                    .Select(g => new AttendanceOptionReponse
                    {
                        Id = g.Key,
                        Name = g.Select(x => x.TeacherName).FirstOrDefault() ?? "Chua phan cong"
                    })
                    .OrderBy(x => x.Name)
                    .ToList(),
                ClassOptions = items
                    .GroupBy(x => x.ClassId)
                    .Select(g => new AttendanceOptionReponse
                    {
                        Id = g.Key,
                        Name = g.Select(x => x.ClassName + " (" + x.CourseCode + ")").FirstOrDefault() ?? "Chua cap nhat"
                    })
                    .OrderBy(x => x.Name)
                    .ToList()
            };
        }

        private static string? NormalizeText(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private async Task<List<TeacherAttendances>> LoadTeacherAttendancesByDateAsync(DateTime dayStart, DateTime dayEnd)
        {
            var items = new List<TeacherAttendances>();
            var connection = _context.Database.GetDbConnection();
            var shouldCloseConnection = connection.State != ConnectionState.Open;

            if (shouldCloseConnection)
            {
                await connection.OpenAsync();
            }

            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = @"
SELECT
    Id,
    ClassSessionId,
    TeacherId,
    TRY_CONVERT(datetime, CheckInAt) AS CheckInAt,
    TRY_CONVERT(datetime, CheckOutAt) AS CheckOutAt,
    Status,
    TRY_CONVERT(datetime, CreatedAt) AS CreatedAt,
    TRY_CONVERT(datetime, UpdatedAt) AS UpdatedAt
FROM TeacherAttendances
WHERE
    (TRY_CONVERT(datetime, CheckInAt) >= @dayStart AND TRY_CONVERT(datetime, CheckInAt) < @dayEnd)
    OR (TRY_CONVERT(datetime, CheckOutAt) >= @dayStart AND TRY_CONVERT(datetime, CheckOutAt) < @dayEnd)
    OR (TRY_CONVERT(datetime, CreatedAt) >= @dayStart AND TRY_CONVERT(datetime, CreatedAt) < @dayEnd)";

                var dayStartParameter = command.CreateParameter();
                dayStartParameter.ParameterName = "@dayStart";
                dayStartParameter.Value = dayStart;
                command.Parameters.Add(dayStartParameter);

                var dayEndParameter = command.CreateParameter();
                dayEndParameter.ParameterName = "@dayEnd";
                dayEndParameter.Value = dayEnd;
                command.Parameters.Add(dayEndParameter);

                await using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    items.Add(new TeacherAttendances
                    {
                        Id = reader.GetInt64(0),
                        ClassSessionId = reader.GetInt64(1),
                        TeacherId = reader.GetInt64(2),
                        CheckInAt = reader.IsDBNull(3) ? default : reader.GetDateTime(3),
                        CheckOutAt = reader.IsDBNull(4) ? null : reader.GetDateTime(4),
                        Status = reader.IsDBNull(5) ? "NotMarked" : reader.GetString(5),
                        CreatedAt = reader.IsDBNull(6) ? null : reader.GetDateTime(6),
                        UpdatedAt = reader.IsDBNull(7) ? null : reader.GetDateTime(7)
                    });
                }
            }
            finally
            {
                if (shouldCloseConnection)
                {
                    await connection.CloseAsync();
                }
            }

            return items;
        }

        private static string NormalizeTeacherAttendanceStatus(string? status)
        {
            return status switch
            {
                "CheckedIn" => "CheckedIn",
                "Completed" => "Completed",
                "Absent" => "Absent",
                _ => "NotMarked"
            };
        }

        private static string BuildTeacherAttendanceNote(TeacherAttendances attendance)
        {
            var status = NormalizeTeacherAttendanceStatus(attendance.Status);

            if (status == "Completed")
            {
                return "Đã hoàn tất chấm công";
            }

            if (status == "CheckedIn")
            {
                return "Đã chấm công vào, chưa chấm công ra";
            }

            if (status == "Absent")
            {
                return "Được đánh dấu vắng mặt";
            }

            return "Chưa có dữ liệu chấm công";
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
                "Monday" => "Thu hai",
                "Tuesday" => "Thu ba",
                "Wednesday" => "Thu tu",
                "Thursday" => "Thu nam",
                "Friday" => "Thu sau",
                "Saturday" => "Thu bay",
                "Sunday" => "Chu nhat",
                _ => dayOfWeek
            };
        }

        private async Task<StudentAttendanceSessionsViewModel> BuildStudentAttendanceSessionsViewModelAsync(
            DateOnly? attendanceDate,
            long? classId,
            long? classSessionId,
            string? studentSearch,
            string? studentStatus)
        {
            var selectedDate = attendanceDate ?? DateOnly.FromDateTime(DateTime.Now);
            studentSearch = NormalizeText(studentSearch);
            studentStatus = NormalizeText(studentStatus);

            var attendedSessionIds = _context.Attendances
                .AsNoTracking()
                .Select(attendance => attendance.ClassSessionId)
                .Distinct();

            var attendedSessionQuery = _context.ClassSessions
                .AsNoTracking()
                .Where(session =>
                    session.ClassId.HasValue &&
                    (session.IsAttendanceTaken || attendedSessionIds.Contains(session.Id)));

            var classOptionRows = await attendedSessionQuery
                .Join(
                    _context.Classes.AsNoTracking(),
                    session => session.ClassId!.Value,
                    currentClass => currentClass.Id,
                    (session, currentClass) => new
                    {
                        currentClass.Id,
                        currentClass.ClassName,
                        currentClass.CourseId
                    })
                .Join(
                    _context.Courses.AsNoTracking(),
                    currentClass => currentClass.CourseId,
                    course => course.Id,
                    (currentClass, course) => new StudentAttendanceOption
                    {
                        Id = currentClass.Id,
                        Name = currentClass.ClassName + " (" + course.CourseCode + ")"
                    })
                .OrderBy(option => option.Name)
                .ToListAsync();

            var classOptions = classOptionRows
                .GroupBy(option => option.Id)
                .Select(group => group.First())
                .OrderBy(option => option.Name)
                .ToList();

            var sessionQuery = attendedSessionQuery;

            if (classId.HasValue)
            {
                sessionQuery = sessionQuery.Where(session => session.ClassId == classId.Value);
            }

            var classSessionRows = await sessionQuery
                .Join(
                    _context.Classes.AsNoTracking(),
                    session => session.ClassId!.Value,
                    currentClass => currentClass.Id,
                    (session, currentClass) => new
                    {
                        Session = session,
                        Class = currentClass
                    })
                .Join(
                    _context.Courses.AsNoTracking(),
                    item => item.Class.CourseId,
                    course => course.Id,
                    (item, course) => new
                    {
                        item.Session.Id,
                        ClassId = item.Class.Id,
                        item.Class.ClassName,
                        item.Session.SessionNumber,
                        item.Session.StudyDate,
                        item.Session.IsAttendanceTaken,
                        item.Session.IsLocked,
                        course.CourseCode,
                        course.CourseName
                    })
                .OrderBy(item => item.ClassName)
                .ThenBy(item => item.SessionNumber)
                .ToListAsync();

            var sessionIds = classSessionRows
                .Select(item => item.Id)
                .Distinct()
                .ToList();

            var classIds = classSessionRows
                .Select(item => item.ClassId)
                .Distinct()
                .ToList();

            var attendanceRows = sessionIds.Count == 0
                ? new List<Attendances>()
                : await _context.Attendances
                    .AsNoTracking()
                    .Where(attendance => sessionIds.Contains(attendance.ClassSessionId))
                    .ToListAsync();

            var enrollmentCounts = classIds.Count == 0
                ? new Dictionary<long, int>()
                : await _context.Enrollments
                    .AsNoTracking()
                    .Where(enrollment =>
                        classIds.Contains(enrollment.ClassId) &&
                        enrollment.Status != "Inactive" &&
                        enrollment.Status != "Cancelled")
                    .GroupBy(enrollment => enrollment.ClassId)
                    .Select(group => new
                    {
                        ClassId = group.Key,
                        Count = group.Select(enrollment => enrollment.StudentId).Distinct().Count()
                    })
                    .ToDictionaryAsync(item => item.ClassId, item => item.Count);

            var sessions = classSessionRows
                .Select(item =>
                {
                    var sessionAttendances = attendanceRows
                        .Where(attendance => attendance.ClassSessionId == item.Id)
                        .GroupBy(attendance => attendance.StudentId)
                        .Select(group => group.OrderByDescending(attendance => attendance.MarkedAt).First())
                        .ToList();

                    var totalStudents = enrollmentCounts.GetValueOrDefault(item.ClassId);
                    var markedStudents = sessionAttendances.Count;
                    var notMarkedStudents = Math.Max(totalStudents - markedStudents, 0);

                    return new StudentAttendanceSessionRow
                    {
                        ClassSessionId = item.Id,
                        ClassId = item.ClassId,
                        ClassName = item.ClassName,
                        CourseCode = item.CourseCode,
                        CourseName = item.CourseName,
                        SessionNumber = item.SessionNumber,
                        StudyDate = item.StudyDate,
                        IsLocked = item.IsLocked,
                        TotalStudents = totalStudents,
                        MarkedStudents = markedStudents,
                        PresentStudents = sessionAttendances.Count(attendance => NormalizeStudentAttendanceStatus(attendance.Status) == "Present"),
                        LateStudents = sessionAttendances.Count(attendance => NormalizeStudentAttendanceStatus(attendance.Status) == "Late"),
                        ExcusedStudents = sessionAttendances.Count(attendance => NormalizeStudentAttendanceStatus(attendance.Status) == "Excused"),
                        AbsentStudents = sessionAttendances.Count(attendance => NormalizeStudentAttendanceStatus(attendance.Status) == "Absent"),
                        NotMarkedStudents = notMarkedStudents,
                        IsAttendanceTaken = item.IsAttendanceTaken || markedStudents > 0
                    };
                })
                .ToList();

            var selectedSession = classSessionId.HasValue
                ? sessions.FirstOrDefault(session => session.ClassSessionId == classSessionId.Value)
                : null;

            selectedSession ??= sessions.FirstOrDefault();

            var students = selectedSession == null
                ? new List<StudentAttendanceStudentRow>()
                : await LoadStudentAttendanceRowsAsync(selectedSession, attendanceRows);

            if (!string.IsNullOrWhiteSpace(studentSearch))
            {
                students = students
                    .Where(student =>
                        student.StudentName.Contains(studentSearch, StringComparison.OrdinalIgnoreCase) ||
                        student.StudentCode.Contains(studentSearch, StringComparison.OrdinalIgnoreCase) ||
                        student.Level.Contains(studentSearch, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            if (!string.IsNullOrWhiteSpace(studentStatus))
            {
                students = students
                    .Where(student => student.Status == studentStatus)
                    .ToList();
            }

            return new StudentAttendanceSessionsViewModel
            {
                Filter = new StudentAttendanceFilter
                {
                    AttendanceDate = selectedDate,
                    ClassId = classId,
                    ClassSessionId = selectedSession?.ClassSessionId,
                    StudentSearch = studentSearch,
                    StudentStatus = studentStatus
                },
                Summary = new StudentAttendanceSummary
                {
                    TotalSessions = sessions.Count,
                    TakenSessions = sessions.Count(session => session.IsAttendanceTaken),
                    TotalStudents = selectedSession?.TotalStudents ?? 0,
                    PresentStudents = selectedSession?.PresentStudents ?? 0,
                    LateStudents = selectedSession?.LateStudents ?? 0,
                    ExcusedStudents = selectedSession?.ExcusedStudents ?? 0,
                    AbsentStudents = selectedSession?.AbsentStudents ?? 0,
                    NotMarkedStudents = selectedSession?.NotMarkedStudents ?? 0
                },
                ClassOptions = classOptions,
                Sessions = sessions,
                SelectedSession = selectedSession,
                Students = students
            };
        }

        private async Task<List<StudentAttendanceStudentRow>> LoadStudentAttendanceRowsAsync(
            StudentAttendanceSessionRow selectedSession,
            List<Attendances> loadedAttendanceRows)
        {
            var attendanceLookup = loadedAttendanceRows
                .Where(attendance => attendance.ClassSessionId == selectedSession.ClassSessionId)
                .GroupBy(attendance => attendance.StudentId)
                .ToDictionary(
                    group => group.Key,
                    group => group.OrderByDescending(attendance => attendance.MarkedAt).First());

            var studentRows = await _context.Enrollments
                .AsNoTracking()
                .Where(enrollment =>
                    enrollment.ClassId == selectedSession.ClassId &&
                    enrollment.Status != "Inactive" &&
                    enrollment.Status != "Cancelled")
                .Join(
                    _context.Students.AsNoTracking().Include(student => student.User),
                    enrollment => enrollment.StudentId,
                    student => student.Id,
                    (enrollment, student) => new
                    {
                        StudentId = student.Id,
                        student.User.Username,
                        StudentName = student.User.FullName,
                        student.Level
                    })
                .OrderBy(student => student.StudentName)
                .ToListAsync();

            return studentRows
                .GroupBy(student => student.StudentId)
                .Select(group => group.First())
                .Select(student =>
                {
                    attendanceLookup.TryGetValue(student.StudentId, out var attendance);
                    var status = NormalizeStudentAttendanceStatus(attendance?.Status);

                    return new StudentAttendanceStudentRow
                    {
                        StudentId = student.StudentId,
                        StudentCode = student.Username ?? ("HV" + student.StudentId.ToString("0000")),
                        StudentName = student.StudentName,
                        Level = student.Level,
                        Status = status,
                        StatusText = BuildStudentAttendanceStatusText(status),
                        StatusClass = BuildStudentAttendanceStatusClass(status),
                        Note = attendance?.Note ?? "",
                        MarkedAtText = attendance == null
                            ? "Chưa điểm danh"
                            : attendance.MarkedAt.ToString("HH:mm dd/MM/yyyy")
                    };
                })
                .ToList();
        }

        private static string NormalizeStudentAttendanceStatus(string? status)
        {
            return status switch
            {
                "Present" => "Present",
                "Late" => "Late",
                "Excused" => "Excused",
                "Absent" => "Absent",
                "CM" => "Present",
                "M" => "Late",
                "CP" => "Excused",
                "KP" => "Absent",
                _ => "NotMarked"
            };
        }

        private static string BuildStudentAttendanceStatusText(string status)
        {
            return status switch
            {
                "Present" => "Có mặt",
                "Late" => "Muộn",
                "Excused" => "Có phép",
                "Absent" => "Không phép",
                "NotMarked" => "Chưa điểm danh",
                _ => "Chưa cập nhật"
            };
        }

        private static string BuildStudentAttendanceStatusClass(string status)
        {
            return status switch
            {
                "Present" => "border-emerald-100 bg-emerald-50 text-emerald-700",
                "Late" => "border-amber-100 bg-amber-50 text-amber-700",
                "Excused" => "border-sky-100 bg-sky-50 text-sky-700",
                "Absent" => "border-rose-100 bg-rose-50 text-rose-700",
                "NotMarked" => "border-slate-200 bg-slate-50 text-slate-600",
                _ => "border-slate-200 bg-slate-50 text-slate-600"
            };
        }
    }

    public class StudentAttendanceSessionsViewModel
    {
        public StudentAttendanceFilter Filter { get; set; } = new StudentAttendanceFilter();
        public StudentAttendanceSummary Summary { get; set; } = new StudentAttendanceSummary();
        public List<StudentAttendanceOption> ClassOptions { get; set; } = new List<StudentAttendanceOption>();
        public List<StudentAttendanceSessionRow> Sessions { get; set; } = new List<StudentAttendanceSessionRow>();
        public StudentAttendanceSessionRow? SelectedSession { get; set; }
        public List<StudentAttendanceStudentRow> Students { get; set; } = new List<StudentAttendanceStudentRow>();
    }

    public class StudentAttendanceFilter
    {
        public DateOnly AttendanceDate { get; set; }
        public long? ClassId { get; set; }
        public long? ClassSessionId { get; set; }
        public string? StudentSearch { get; set; }
        public string? StudentStatus { get; set; }
    }

    public class StudentAttendanceSummary
    {
        public int TotalSessions { get; set; }
        public int TakenSessions { get; set; }
        public int TotalStudents { get; set; }
        public int PresentStudents { get; set; }
        public int LateStudents { get; set; }
        public int ExcusedStudents { get; set; }
        public int AbsentStudents { get; set; }
        public int NotMarkedStudents { get; set; }
    }

    public class StudentAttendanceOption
    {
        public long Id { get; set; }
        public string Name { get; set; } = "";
    }

    public class StudentAttendanceSessionRow
    {
        public long ClassSessionId { get; set; }
        public long ClassId { get; set; }
        public string ClassName { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public int SessionNumber { get; set; }
        public DateOnly StudyDate { get; set; }
        public bool IsAttendanceTaken { get; set; }
        public bool IsLocked { get; set; }
        public int TotalStudents { get; set; }
        public int MarkedStudents { get; set; }
        public int PresentStudents { get; set; }
        public int LateStudents { get; set; }
        public int ExcusedStudents { get; set; }
        public int AbsentStudents { get; set; }
        public int NotMarkedStudents { get; set; }
    }

    public class StudentAttendanceStudentRow
    {
        public long StudentId { get; set; }
        public string StudentCode { get; set; } = "";
        public string StudentName { get; set; } = "";
        public string Level { get; set; } = "";
        public string Status { get; set; } = "";
        public string StatusText { get; set; } = "";
        public string StatusClass { get; set; } = "";
        public string Note { get; set; } = "";
        public string MarkedAtText { get; set; } = "";
    }
}
