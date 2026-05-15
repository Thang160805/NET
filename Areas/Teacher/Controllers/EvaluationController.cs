using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Teacher.Models.Evaluation;
using TTTA.Models;

namespace TTTA.Areas.Teacher.Controllers
{
    [Area("Teacher")]
    public class EvaluationController : Controller
    {
        private readonly DataContext _context;
        public EvaluationController(DataContext dataContext)
        {
            _context = dataContext;
        }

        public async Task<IActionResult> Index()
        {
            var teacher = await GetCurrentTeacherAsync();
            if (teacher == null)
            {
                return RedirectToAction("Index", "Login");
            }

            var classes = await BuildTeacherClassesAsync(teacher);

            var model = new TeacherEvaluationViewModel
            {
                Summary = new TeacherEvaluationSummaryResponse
                {
                    TeacherName = teacher.User.FullName,
                    TotalClasses = classes.Count,
                    TotalStudents = classes.Sum(x => x.StudentCount),
                    ActiveClasses = classes.Count(x => x.StatusText == "Đang học"),
                    UpcomingClasses = classes.Count(x => x.StatusText == "Sắp khai giảng")
                },
                Classes = classes
            };

            return View(model);
        }

        public async Task<IActionResult> ClassDetail(long? classId)
        {
            var teacher = await GetCurrentTeacherAsync();
            if (teacher == null)
            {
                return RedirectToAction("Index", "Login");
            }

            if (!classId.HasValue)
            {
                TempData["ToastMessage"] = "Không tìm thấy lớp học cần xem.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index));
            }

            var classes = await BuildTeacherClassesAsync(teacher);
            var selectedClass = classes.FirstOrDefault(x => x.ClassId == classId.Value);

            if (selectedClass == null)
            {
                TempData["ToastMessage"] = "Lớp học không thuộc phạm vi quản lý của giáo viên.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index));
            }

            var students = await _context.Enrollments
                .AsNoTracking()
                .Where(e => e.ClassId == selectedClass.ClassId)
                .Join(
                    _context.Students.AsNoTracking().Include(s => s.User),
                    enrollment => enrollment.StudentId,
                    student => student.Id,
                    (enrollment, student) => new TeacherEvaluationStudentResponse
                    {
                        StudentId = student.Id,
                        StudentName = student.User.FullName,
                        Email = student.User.Email,
                        Phone = student.User.Phone,
                        EnrollmentStatus = string.IsNullOrWhiteSpace(enrollment.Status) ? "Đang học" : enrollment.Status
                    })
                .OrderBy(x => x.StudentName)
                .ToListAsync();

            var model = new TeacherEvaluationViewModel
            {
                Summary = new TeacherEvaluationSummaryResponse
                {
                    TeacherName = teacher.User.FullName,
                    TotalClasses = classes.Count,
                    TotalStudents = classes.Sum(x => x.StudentCount),
                    ActiveClasses = classes.Count(x => x.StatusText == "Đang học"),
                    UpcomingClasses = classes.Count(x => x.StatusText == "Sắp khai giảng")
                },
                SelectedClassId = selectedClass.ClassId,
                SelectedClass = new TeacherEvaluationSelectedClassResponse
                {
                    ClassId = selectedClass.ClassId,
                    ClassName = selectedClass.ClassName,
                    CourseName = selectedClass.CourseName,
                    CourseCode = selectedClass.CourseCode,
                    LevelName = selectedClass.LevelName,
                    TeacherName = teacher.User.FullName,
                    RoomDisplay = selectedClass.RoomDisplay,
                    ScheduleDisplay = selectedClass.ScheduleDisplay,
                    StartDateText = selectedClass.StartDateText,
                    StudentCount = selectedClass.StudentCount
                },
                Students = students
            };

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> StudentEvaluation(long? classId, long? studentId, string? gradeType)
        {
            var teacher = await GetCurrentTeacherAsync();
            if (teacher == null)
            {
                return RedirectToAction("Index", "Login");
            }

            if (!classId.HasValue || !studentId.HasValue)
            {
                TempData["ToastMessage"] = "Thiếu thông tin lớp hoặc học viên cần đánh giá.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index));
            }

            var classes = await BuildTeacherClassesAsync(teacher);
            var selectedClass = classes.FirstOrDefault(x => x.ClassId == classId.Value);
            if (selectedClass == null)
            {
                TempData["ToastMessage"] = "Lớp học không thuộc phạm vi quản lý của giáo viên.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index));
            }

            var student = await _context.Enrollments
                .AsNoTracking()
                .Where(e => e.ClassId == selectedClass.ClassId && e.StudentId == studentId.Value)
                .Join(
                    _context.Students.AsNoTracking().Include(s => s.User),
                    enrollment => enrollment.StudentId,
                    studentRow => studentRow.Id,
                    (enrollment, studentRow) => new TeacherEvaluationStudentResponse
                    {
                        StudentId = studentRow.Id,
                        StudentName = studentRow.User.FullName,
                        Email = studentRow.User.Email,
                        Phone = studentRow.User.Phone,
                        EnrollmentStatus = string.IsNullOrWhiteSpace(enrollment.Status) ? "Đang học" : enrollment.Status
                    })
                .FirstOrDefaultAsync();

            if (student == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy học viên trong lớp đã chọn.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(ClassDetail), new { classId = classId.Value });
            }

            var selectedGradeType = NormalizeGradeType(gradeType);

            var grade = await _context.Grades
                .AsNoTracking()
                .Where(g => g.ClassId == selectedClass.ClassId && g.StudentId == student.StudentId && g.GradeType == selectedGradeType)
                .OrderByDescending(g => g.UpdatedAt ?? g.CreatedAt)
                .FirstOrDefaultAsync();

            ViewBag.SelectedClass = new TeacherEvaluationSelectedClassResponse
            {
                ClassId = selectedClass.ClassId,
                ClassName = selectedClass.ClassName,
                CourseName = selectedClass.CourseName,
                CourseCode = selectedClass.CourseCode,
                LevelName = selectedClass.LevelName,
                TeacherName = teacher.User.FullName,
                RoomDisplay = selectedClass.RoomDisplay,
                ScheduleDisplay = selectedClass.ScheduleDisplay,
                StartDateText = selectedClass.StartDateText,
                StudentCount = selectedClass.StudentCount
            };
            ViewBag.Student = student;
            ViewBag.GradeId = grade?.Id;
            ViewBag.GradeType = selectedGradeType;
            ViewBag.Score = grade?.Score;
            ViewBag.Comment = grade?.Comment ?? "";
            ViewBag.GradedAt = grade?.GradedAt;

            return View();
        }

        [HttpPost]
        [AutoValidateAntiforgeryToken]
        public async Task<IActionResult> StudentEvaluation(long classId, long studentId, string gradeType, double score, string? comment, long? gradeId)
        {
            var teacher = await GetCurrentTeacherAsync();
            if (teacher == null)
            {
                return RedirectToAction("Index", "Login");
            }

            var classes = await BuildTeacherClassesAsync(teacher);
            var selectedClass = classes.FirstOrDefault(x => x.ClassId == classId);
            if (selectedClass == null)
            {
                TempData["ToastMessage"] = "Lớp học không thuộc phạm vi quản lý của giáo viên.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index));
            }

            var studentExists = await _context.Enrollments
                .AsNoTracking()
                .AnyAsync(e => e.ClassId == classId && e.StudentId == studentId);

            if (!studentExists)
            {
                TempData["ToastMessage"] = "Không tìm thấy học viên trong lớp đã chọn.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(ClassDetail), new { classId });
            }

            var normalizedGradeType = NormalizeGradeType(gradeType);
            if (score < 0 || score > 10)
            {
                TempData["ToastMessage"] = "Điểm đánh giá phải nằm trong khoảng từ 0 đến 10.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(StudentEvaluation), new { classId, studentId, gradeType = normalizedGradeType });
            }

            var now = DateTime.Now;

            var grade = await _context.Grades
                .FirstOrDefaultAsync(g =>
                    g.ClassId == classId &&
                    g.StudentId == studentId &&
                    g.GradeType == normalizedGradeType &&
                    (!gradeId.HasValue || g.Id == gradeId.Value));

            var isNewGrade = false;
            if (grade == null)
            {
                grade = await _context.Grades
                    .FirstOrDefaultAsync(g =>
                        g.ClassId == classId &&
                        g.StudentId == studentId &&
                        g.GradeType == normalizedGradeType);
            }

            if (grade == null)
            {
                grade = new Grades
                {
                    StudentId = studentId,
                    ClassId = classId,
                    GradeType = normalizedGradeType,
                    Score = score,
                    Comment = comment?.Trim() ?? "",
                    GradedAt = now,
                    CreatedAt = now,
                    UpdatedAt = now
                };

                _context.Grades.Add(grade);
                isNewGrade = true;
            }
            else
            {
                grade.Score = score;
                grade.Comment = comment?.Trim() ?? "";
                grade.GradedAt = now;
                grade.UpdatedAt = now;
            }

            await _context.SaveChangesAsync();

            TempData["ToastMessage"] = isNewGrade
                ? "Lưu đánh giá học viên thành công."
                : "Cập nhật đánh giá học viên thành công.";
            TempData["ToastType"] = "success";

            return RedirectToAction(nameof(StudentEvaluation), new
            {
                classId,
                studentId,
                gradeType = normalizedGradeType
            });
        }

        private async Task<List<TeacherEvaluationClassResponse>> BuildTeacherClassesAsync(Teachers teacher)
        {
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
                        classes.RoomId,
                        classes.ClassName,
                        classes.StartDate,
                        classes.Status,
                        course.CourseName,
                        course.CourseCode,
                        course.Level,
                        course.MaxStudents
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
                        item.StartDate,
                        item.Status,
                        item.CourseName,
                        item.CourseCode,
                        item.Level,
                        item.MaxStudents,
                        RoomName = room.RoomName,
                        RoomCode = room.RoomCode
                    })
                .OrderBy(x => x.ClassName)
                .ToListAsync();

            var classIds = classRows
                .Select(x => x.ClassId)
                .ToList();

            var enrollmentCounts = classIds.Count == 0
                ? new Dictionary<long, int>()
                : await _context.Enrollments
                    .AsNoTracking()
                    .Where(e => classIds.Contains(e.ClassId))
                    .GroupBy(e => e.ClassId)
                    .ToDictionaryAsync(g => g.Key, g => g.Count());

            var scheduleRows = classIds.Count == 0
                ? new List<EvaluationScheduleLookupRow>()
                : await _context.Classes
                    .AsNoTracking()
                    .Where(cs => classIds.Contains(cs.Id))
                    .Join(
                        _context.CourseSchedules.AsNoTracking(),
                        classes => classes.ScheduleGroupId,
                        courseSchedule => courseSchedule.ScheduleGroupId,
                        (classes, courseSchedule) => new EvaluationScheduleLookupRow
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

            return classRows
                .Select(x =>
                {
                    var schedules = scheduleLookup.GetValueOrDefault(x.ClassId, new List<EvaluationScheduleLookupRow>());
                    var studentCount = enrollmentCounts.GetValueOrDefault(x.ClassId);

                    return new TeacherEvaluationClassResponse
                    {
                        ClassId = x.ClassId,
                        CourseId = x.CourseId,
                        ClassName = x.ClassName,
                        CourseName = x.CourseName,
                        CourseCode = x.CourseCode,
                        LevelName = string.IsNullOrWhiteSpace(x.Level) ? "Lớp học" : x.Level,
                        StudentCount = studentCount,
                        SessionPerWeek = schedules.Count,
                        MaxStudents = x.MaxStudents,
                        RoomDisplay = string.IsNullOrWhiteSpace(x.RoomCode)
                            ? x.RoomName
                            : x.RoomName + " (" + x.RoomCode + ")",
                        ScheduleDisplay = BuildScheduleSummary(schedules),
                        StatusText = MapClassStatusText(x.Status),
                        StatusClass = MapClassStatusClass(x.Status),
                        StartDateText = x.StartDate.ToString("dd/MM/yyyy")
                    };
                })
                .ToList();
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

        private static string BuildScheduleSummary(List<EvaluationScheduleLookupRow> schedules)
        {
            if (schedules == null || schedules.Count == 0)
            {
                return "Chưa gán lịch";
            }

            var dayTexts = schedules
                .OrderBy(x => GetDayOrder(x.DayOfWeek))
                .ThenBy(x => x.StartTime)
                .Select(x => TranslateDayOfWeek(x.DayOfWeek))
                .Distinct()
                .ToList();

            var firstSchedule = schedules
                .OrderBy(x => GetDayOrder(x.DayOfWeek))
                .ThenBy(x => x.StartTime)
                .First();

            return string.Join(", ", dayTexts) + " • " + firstSchedule.StartTime.ToString("HH:mm") + " - " + firstSchedule.EndTime.ToString("HH:mm");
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

        private static string MapClassStatusText(string? status)
        {
            return status switch
            {
                "Active" => "Đang học",
                "Open" => "Đang học",
                "Upcoming" => "Sắp khai giảng",
                "Pending" => "Sắp khai giảng",
                "Completed" => "Đã kết thúc",
                "Closed" => "Đã kết thúc",
                _ => "Đang theo dõi"
            };
        }

        private static string MapClassStatusClass(string? status)
        {
            return status switch
            {
                "Active" => "bg-emerald-50 text-emerald-700",
                "Open" => "bg-emerald-50 text-emerald-700",
                "Upcoming" => "bg-amber-50 text-amber-700",
                "Pending" => "bg-amber-50 text-amber-700",
                "Completed" => "bg-slate-100 text-slate-700",
                "Closed" => "bg-slate-100 text-slate-700",
                _ => "bg-sky-50 text-sky-700"
            };
        }

        private static string NormalizeGradeType(string? gradeType)
        {
            return gradeType switch
            {
                "Final" => "Final",
                _ => "Periodic"
            };
        }

        private sealed class EvaluationScheduleLookupRow
        {
            public long ClassId { get; set; }
            public string DayOfWeek { get; set; } = "";
            public TimeOnly StartTime { get; set; }
            public TimeOnly EndTime { get; set; }
        }
    }
}
