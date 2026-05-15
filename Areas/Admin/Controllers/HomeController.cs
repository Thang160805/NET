using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Admin.Models.Home;
using TTTA.Areas.Admin.Models.Profile;
using TTTA.Models;
using TTTA.Utilities;

namespace TTTA.Areas.Admin.Controllers
{
    [Area("Admin")]
    public class HomeController : Controller
    {
        private const string CourseRegistrationStatusCancelled = "Cancelled";
        private const string CourseRegistrationStatusRejected = "Rejected";

        private readonly DataContext _context;

        public HomeController(DataContext dataContext)
        {
            _context = dataContext;
        }

        public async Task<IActionResult> Index()
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            var model = await BuildHomeViewModelAsync();
            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var admin = await GetCurrentAdminAsync();
            if (admin == null)
            {
                return RedirectToAction("Index", "Login");
            }

            return View(BuildProfileResponse(admin));
        }

        [HttpPost]
        [AutoValidateAntiforgeryToken]
        public async Task<IActionResult> Profile(AdminProfileRequest request)
        {
            var admin = await GetCurrentAdminAsync(false);
            if (admin == null)
            {
                return RedirectToAction("Index", "Login");
            }

            if (string.IsNullOrWhiteSpace(request.FullName))
            {
                TempData["ToastMessage"] = "Họ và tên không được để trống.";
                TempData["ToastType"] = "error";
                return View(BuildProfileResponseFromRequest(admin, request));
            }

            if (string.IsNullOrWhiteSpace(request.Email))
            {
                TempData["ToastMessage"] = "Email không được để trống.";
                TempData["ToastType"] = "error";
                return View(BuildProfileResponseFromRequest(admin, request));
            }

            var emailExists = await _context.Users
                .AsNoTracking()
                .AnyAsync(u => u.Email == request.Email.Trim() && u.Id != admin.Id);

            if (emailExists)
            {
                TempData["ToastMessage"] = "Email đã được sử dụng bởi tài khoản khác.";
                TempData["ToastType"] = "error";
                return View(BuildProfileResponseFromRequest(admin, request));
            }

            var adminToUpdate = await _context.Users
                .FirstOrDefaultAsync(u => u.Id == admin.Id && u.Role == "Admin");

            if (adminToUpdate == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy tài khoản quản trị để cập nhật.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Profile));
            }

            adminToUpdate.FullName = request.FullName.Trim();
            adminToUpdate.Email = request.Email.Trim();
            adminToUpdate.Phone = request.Phone?.Trim() ?? "";
            adminToUpdate.Address = request.Address?.Trim() ?? "";
            adminToUpdate.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();

            HttpContext.Session.SetString("AdminFullName", adminToUpdate.FullName ?? "");
            HttpContext.Session.SetString("AdminUsername", adminToUpdate.Username ?? "");

            TempData["ToastMessage"] = "Cập nhật thông tin cá nhân thành công.";
            TempData["ToastType"] = "success";
            return RedirectToAction(nameof(Profile));
        }

        [HttpGet]
        public async Task<IActionResult> ChangePassword()
        {
            var admin = await GetCurrentAdminAsync();
            if (admin == null)
            {
                return RedirectToAction("Index", "Login");
            }

            return View(BuildChangePasswordResponse(admin));
        }

        [HttpPost]
        [AutoValidateAntiforgeryToken]
        public async Task<IActionResult> ChangePassword(AdminChangePasswordRequest request)
        {
            var admin = await GetCurrentAdminAsync(false);
            if (admin == null)
            {
                return RedirectToAction("Index", "Login");
            }

            if (string.IsNullOrWhiteSpace(request.CurrentPassword) ||
                string.IsNullOrWhiteSpace(request.NewPassword) ||
                string.IsNullOrWhiteSpace(request.ConfirmPassword))
            {
                TempData["ToastMessage"] = "Vui lòng nhập đầy đủ thông tin đổi mật khẩu.";
                TempData["ToastType"] = "error";
                return View(BuildChangePasswordResponse(admin));
            }

            if (!IsPasswordMatched(admin.Password, request.CurrentPassword))
            {
                TempData["ToastMessage"] = "Mật khẩu hiện tại không chính xác.";
                TempData["ToastType"] = "error";
                return View(BuildChangePasswordResponse(admin));
            }

            if (request.NewPassword.Length < 8)
            {
                TempData["ToastMessage"] = "Mật khẩu mới cần có ít nhất 8 ký tự.";
                TempData["ToastType"] = "error";
                return View(BuildChangePasswordResponse(admin));
            }

            if (request.NewPassword != request.ConfirmPassword)
            {
                TempData["ToastMessage"] = "Mật khẩu xác nhận không khớp.";
                TempData["ToastType"] = "error";
                return View(BuildChangePasswordResponse(admin));
            }

            var adminToUpdate = await _context.Users
                .FirstOrDefaultAsync(u => u.Id == admin.Id && u.Role == "Admin");

            if (adminToUpdate == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy tài khoản quản trị để cập nhật mật khẩu.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Profile));
            }

            adminToUpdate.Password = request.NewPassword;
            adminToUpdate.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();

            TempData["ToastMessage"] = "Đổi mật khẩu thành công.";
            TempData["ToastType"] = "success";
            return RedirectToAction(nameof(Profile));
        }

        private async Task<Users?> GetCurrentAdminAsync(bool asNoTracking = true)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return null;
            }

            var adminIdText = HttpContext.Session.GetString("AdminId");
            if (string.IsNullOrWhiteSpace(adminIdText) || !long.TryParse(adminIdText, out var adminId))
            {
                TempData["ToastMessage"] = "Phiên đăng nhập không hợp lệ.";
                TempData["ToastType"] = "error";
                return null;
            }

            IQueryable<Users> query = _context.Users;
            if (asNoTracking)
            {
                query = query.AsNoTracking();
            }

            var admin = await query.FirstOrDefaultAsync(u => u.Id == adminId && u.Role == "Admin");
            if (admin == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy tài khoản quản trị.";
                TempData["ToastType"] = "error";
                return null;
            }

            return admin;
        }

        private static AdminProfileResponse BuildProfileResponse(Users admin)
        {
            return new AdminProfileResponse
            {
                AdminId = admin.Id,
                AdminCode = "AD" + admin.Id.ToString("000"),
                FullName = admin.FullName ?? "",
                Initials = BuildInitials(admin.FullName),
                Username = admin.Username ?? "",
                Email = admin.Email ?? "",
                Phone = admin.Phone ?? "",
                Address = admin.Address ?? "",
                RoleText = "Quản lý trung tâm",
                DepartmentText = "Vận hành",
                StatusText = BuildStatusText(admin.IsActive),
                StatusClass = BuildStatusClass(admin.IsActive),
                CreatedAtText = FormatDateTime(admin.CreatedAt),
                UpdatedAtText = FormatDateTime(admin.UpdatedAt)
            };
        }

        private static AdminProfileResponse BuildProfileResponseFromRequest(Users admin, AdminProfileRequest request)
        {
            var response = BuildProfileResponse(admin);
            response.FullName = request.FullName;
            response.Email = request.Email;
            response.Phone = request.Phone;
            response.Address = request.Address;
            response.Initials = BuildInitials(request.FullName);
            return response;
        }

        private static AdminChangePasswordResponse BuildChangePasswordResponse(Users admin)
        {
            return new AdminChangePasswordResponse
            {
                AdminId = admin.Id,
                AdminCode = "AD" + admin.Id.ToString("000"),
                FullName = admin.FullName ?? "",
                Username = admin.Username ?? "",
                Email = admin.Email ?? "",
                StatusText = BuildStatusText(admin.IsActive)
            };
        }

        private static bool IsPasswordMatched(string? storedPassword, string currentPassword)
        {
            if (string.IsNullOrEmpty(storedPassword))
            {
                return false;
            }

            return storedPassword == currentPassword || storedPassword == Function.MD5Password(currentPassword);
        }

        private static string BuildInitials(string? fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName))
            {
                return "AD";
            }

            var parts = fullName
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Take(2)
                .Select(x => char.ToUpperInvariant(x[0]).ToString());

            var initials = string.Join("", parts);
            return string.IsNullOrWhiteSpace(initials) ? "AD" : initials;
        }

        private static string BuildStatusText(bool? isActive)
        {
            return isActive == false ? "Tạm ngưng" : "Đang hoạt động";
        }

        private static string BuildStatusClass(bool? isActive)
        {
            return isActive == false ? "badge badge-inactive" : "badge badge-active";
        }

        private static string FormatDateTime(DateTime? value)
        {
            return value.HasValue ? value.Value.ToString("dd/MM/yyyy HH:mm") : "Chưa cập nhật";
        }

        private async Task<AdminHomeViewModel> BuildHomeViewModelAsync()
        {
            var now = DateTime.Now;
            var today = DateOnly.FromDateTime(now);
            var monthStart = new DateTime(now.Year, now.Month, 1);
            var nextMonthStart = monthStart.AddMonths(1);
            var previousMonthStart = monthStart.AddMonths(-1);

            var validRegistrations = _context.CourseRegistrations
                .AsNoTracking()
                .Where(x =>
                    x.Status != CourseRegistrationStatusCancelled &&
                    x.Status != CourseRegistrationStatusRejected);

            var totalStudents = await validRegistrations
                .Select(x => x.StudentId)
                .Distinct()
                .CountAsync();

            var studentsThisMonth = await validRegistrations
                .Where(x =>
                    x.RegisteredAt >= monthStart &&
                    x.RegisteredAt < nextMonthStart)
                .Select(x => x.StudentId)
                .Distinct()
                .CountAsync();

            var studentsPreviousMonth = await validRegistrations
                .Where(x =>
                    x.RegisteredAt >= previousMonthStart &&
                    x.RegisteredAt < monthStart)
                .Select(x => x.StudentId)
                .Distinct()
                .CountAsync();

            var totalTeachers = await _context.Teachers
                .AsNoTracking()
                .CountAsync();

            var newTeachersThisMonth = await _context.Teachers
                .AsNoTracking()
                .CountAsync(x =>
                    x.CreatedAt.HasValue &&
                    x.CreatedAt.Value >= monthStart &&
                    x.CreatedAt.Value < nextMonthStart);

            var activeClasses = await _context.Classes
                .AsNoTracking()
                .CountAsync(x => x.Status == "Active" || x.Status == "Open");

            var todayClasses = await _context.ClassSessions
                .AsNoTracking()
                .CountAsync(x => x.StudyDate == today);

            var monthRevenue = await _context.StudentPayments
                .AsNoTracking()
                .Where(x => x.PaidAt >= monthStart && x.PaidAt < nextMonthStart)
                .SumAsync(x => (decimal?)x.Amount) ?? 0m;

            var previousMonthRevenue = await _context.StudentPayments
                .AsNoTracking()
                .Where(x => x.PaidAt >= previousMonthStart && x.PaidAt < monthStart)
                .SumAsync(x => (decimal?)x.Amount) ?? 0m;

            var revenuePoints = await BuildRevenuePointsAsync(monthStart);
            var studentDistributions = await BuildStudentDistributionAsync();
            var recentActivities = await BuildRecentActivitiesAsync();
            var systemStatus = await BuildSystemStatusAsync(monthStart, today);

            var model = new AdminHomeViewModel
            {
                Summary = new AdminHomeSummaryResponse
                {
                    TotalStudents = totalStudents,
                    StudentGrowthPercent = CalculatePercent(studentsThisMonth, studentsPreviousMonth),
                    TotalTeachers = totalTeachers,
                    NewTeachersThisMonth = newTeachersThisMonth,
                    ActiveClasses = activeClasses,
                    TodayClasses = todayClasses,
                    MonthRevenue = monthRevenue,
                    RevenueGrowthPercent = CalculatePercent(monthRevenue, previousMonthRevenue)
                },
                SystemStatus = systemStatus,
                RevenuePoints = revenuePoints,
                StudentDistributions = studentDistributions,
                RecentActivities = recentActivities,
                QuarterText = BuildQuarterText(now)
            };

            model.RevenueLabelsJson = JsonSerializer.Serialize(revenuePoints.Select(x => x.Label));
            model.RevenueDataJson = JsonSerializer.Serialize(revenuePoints.Select(x => x.Amount));
            model.StudentLabelsJson = JsonSerializer.Serialize(studentDistributions.Select(x => x.Label));
            model.StudentDataJson = JsonSerializer.Serialize(studentDistributions.Select(x => x.Count));

            return model;
        }

        private async Task<List<AdminHomeRevenuePointResponse>> BuildRevenuePointsAsync(DateTime monthStart)
        {
            var points = new List<AdminHomeRevenuePointResponse>();

            for (var index = 5; index >= 0; index--)
            {
                var start = monthStart.AddMonths(-index);
                var end = start.AddMonths(1);
                var amount = await _context.StudentPayments
                    .AsNoTracking()
                    .Where(x => x.PaidAt >= start && x.PaidAt < end)
                    .SumAsync(x => (decimal?)x.Amount) ?? 0m;

                points.Add(new AdminHomeRevenuePointResponse
                {
                    Label = start.ToString("MM/yyyy", CultureInfo.InvariantCulture),
                    Amount = amount
                });
            }

            return points;
        }

        private async Task<List<AdminHomeStudentDistributionResponse>> BuildStudentDistributionAsync()
        {
            var registrationRows = await _context.CourseRegistrations
                .AsNoTracking()
                .Where(registration =>
                    registration.Status != CourseRegistrationStatusCancelled &&
                    registration.Status != CourseRegistrationStatusRejected)
                .Join(
                    _context.CourseScheduleGroups.AsNoTracking(),
                    registration => registration.CourseScheduleGroupId,
                    scheduleGroup => scheduleGroup.Id,
                    (registration, scheduleGroup) => new
                    {
                        registration.StudentId,
                        scheduleGroup.CourseId
                    })
                .Join(
                    _context.Courses.AsNoTracking(),
                    item => item.CourseId,
                    course => course.Id,
                    (item, course) => new
                    {
                        item.StudentId,
                        course.Level
                    })
                .ToListAsync();

            return registrationRows
                .GroupBy(x => string.IsNullOrWhiteSpace(x.Level) ? "Khác" : x.Level.Trim())
                .Select(g => new AdminHomeStudentDistributionResponse
                {
                    Label = g.Key,
                    Count = g.Select(x => x.StudentId).Distinct().Count()
                })
                .OrderByDescending(x => x.Count)
                .Take(6)
                .ToList();
        }

        private async Task<List<AdminHomeActivityResponse>> BuildRecentActivitiesAsync()
        {
            var activities = new List<AdminHomeActivityResponse>();

            activities.AddRange(await BuildRegistrationActivitiesAsync());
            activities.AddRange(await BuildPaymentActivitiesAsync());
            activities.AddRange(await BuildAttendanceActivitiesAsync());
            activities.AddRange(await BuildReportActivitiesAsync());
            activities.AddRange(await BuildConsultationActivitiesAsync());

            return activities
                .OrderByDescending(x => x.CreatedAt)
                .Take(5)
                .Select(x =>
                {
                    x.TimeText = BuildRelativeTimeText(x.CreatedAt);
                    return x;
                })
                .ToList();
        }

        private async Task<List<AdminHomeActivityResponse>> BuildRegistrationActivitiesAsync()
        {
            var rows = await _context.CourseRegistrations
                .AsNoTracking()
                .Where(x => x.Status != "Cancelled")
                .Join(
                    _context.Students.AsNoTracking(),
                    registration => registration.StudentId,
                    student => student.Id,
                    (registration, student) => new
                    {
                        registration.StudentId,
                        registration.CourseScheduleGroupId,
                        registration.RegisteredAt,
                        StudentName = student.User.FullName
                    })
                .Join(
                    _context.CourseScheduleGroups.AsNoTracking(),
                    item => item.CourseScheduleGroupId,
                    group => group.Id,
                    (item, group) => new
                    {
                        item.StudentName,
                        item.RegisteredAt,
                        group.CourseId
                    })
                .Join(
                    _context.Courses.AsNoTracking(),
                    item => item.CourseId,
                    course => course.Id,
                    (item, course) => new
                    {
                        item.StudentName,
                        item.RegisteredAt,
                        course.CourseName
                    })
                .OrderByDescending(x => x.RegisteredAt)
                .Take(3)
                .ToListAsync();

            return rows
                .Select(x => new AdminHomeActivityResponse
                {
                    Type = "registration",
                    Title = "Ghi danh mới: " + x.CourseName,
                    Description = x.StudentName + " đã hoàn tất đăng ký khóa học.",
                    Url = Url.Action("Index", "Student", new { area = "Admin" }) ?? "",
                    CreatedAt = x.RegisteredAt
                })
                .ToList();
        }

        private async Task<List<AdminHomeActivityResponse>> BuildPaymentActivitiesAsync()
        {
            var rows = await _context.StudentPayments
                .AsNoTracking()
                .Join(
                    _context.StudentCourseFees.AsNoTracking(),
                    payment => payment.StudentCourseFeeId,
                    fee => fee.Id,
                    (payment, fee) => new
                    {
                        payment.Id,
                        payment.Amount,
                        payment.PaidAt,
                        fee.StudentId
                    })
                .Join(
                    _context.Students.AsNoTracking(),
                    item => item.StudentId,
                    student => student.Id,
                    (item, student) => new
                    {
                        item.Id,
                        item.Amount,
                        item.PaidAt,
                        StudentName = student.User.FullName
                    })
                .OrderByDescending(x => x.PaidAt)
                .Take(3)
                .ToListAsync();

            return rows
                .Select(x => new AdminHomeActivityResponse
                {
                    Type = "payment",
                    Title = "Thu học phí: " + FormatMoney(x.Amount),
                    Description = x.StudentName + " đã nộp học phí lúc " + x.PaidAt.ToString("HH:mm dd/MM/yyyy"),
                    Url = Url.Action("CreateStudentPayment", "Finance", new { area = "Admin" }) ?? "",
                    CreatedAt = x.PaidAt
                })
                .ToList();
        }

        private async Task<List<AdminHomeActivityResponse>> BuildAttendanceActivitiesAsync()
        {
            var sessionRows = await _context.ClassSessions
                .AsNoTracking()
                .Where(x => x.IsAttendanceTaken && x.ClassId.HasValue)
                .OrderByDescending(x => x.StudyDate)
                .ThenByDescending(x => x.UpdatedAt)
                .ThenByDescending(x => x.CreatedAt)
                .Take(3)
                .Select(x => new
                {
                    x.Id,
                    ClassId = x.ClassId!.Value,
                    x.SessionNumber,
                    x.StudyDate,
                    x.UpdatedAt,
                    x.CreatedAt
                })
                .ToListAsync();

            if (sessionRows.Count == 0)
            {
                return new List<AdminHomeActivityResponse>();
            }

            var sessionIds = sessionRows.Select(x => x.Id).ToList();
            var classIds = sessionRows.Select(x => x.ClassId).Distinct().ToList();

            var classLookup = await _context.Classes
                .AsNoTracking()
                .Where(x => classIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.ClassName);

            var attendanceCounts = await _context.Attendances
                .AsNoTracking()
                .Where(x => sessionIds.Contains(x.ClassSessionId))
                .GroupBy(x => x.ClassSessionId)
                .Select(g => new
                {
                    ClassSessionId = g.Key,
                    Total = g.Count(),
                    Present = g.Count(x => x.Status == "Present" || x.Status == "CM")
                })
                .ToListAsync();

            var countLookup = attendanceCounts.ToDictionary(x => x.ClassSessionId);

            return sessionRows
                .Select(x =>
                {
                    classLookup.TryGetValue(x.ClassId, out var className);
                    countLookup.TryGetValue(x.Id, out var count);

                    return new AdminHomeActivityResponse
                    {
                        Type = "attendance",
                        Title = "Điểm danh: " + (className ?? "Lớp học"),
                        Description = "Buổi " + x.SessionNumber + " đã ghi nhận " + (count?.Present ?? 0) + "/" + (count?.Total ?? 0) + " học viên có mặt.",
                        Url = Url.Action("StudentSessions", "Attendance", new { area = "Admin", classSessionId = x.Id }) ?? "",
                        CreatedAt = x.UpdatedAt ?? x.CreatedAt ?? x.StudyDate.ToDateTime(TimeOnly.MinValue)
                    };
                })
                .ToList();
        }

        private async Task<List<AdminHomeActivityResponse>> BuildReportActivitiesAsync()
        {
            var rows = await _context.TeacherReports
                .AsNoTracking()
                .Join(
                    _context.Teachers.AsNoTracking(),
                    report => report.TeacherId,
                    teacher => teacher.Id,
                    (report, teacher) => new
                    {
                        report.Id,
                        report.ClassId,
                        report.SubmittedAt,
                        TeacherName = teacher.User.FullName
                    })
                .Join(
                    _context.Classes.AsNoTracking(),
                    item => item.ClassId,
                    currentClass => currentClass.Id,
                    (item, currentClass) => new
                    {
                        item.Id,
                        item.TeacherName,
                        item.SubmittedAt,
                        currentClass.ClassName
                    })
                .OrderByDescending(x => x.SubmittedAt)
                .Take(3)
                .ToListAsync();

            return rows
                .Select(x => new AdminHomeActivityResponse
                {
                    Type = "report",
                    Title = "Báo cáo giáo viên: " + x.ClassName,
                    Description = x.TeacherName + " đã gửi báo cáo buổi học.",
                    Url = Url.Action("Details", "Report", new { area = "Admin", id = x.Id }) ?? "",
                    CreatedAt = x.SubmittedAt
                })
                .ToList();
        }

        private async Task<List<AdminHomeActivityResponse>> BuildConsultationActivitiesAsync()
        {
            var rows = await _context.Consultations
                .AsNoTracking()
                .OrderByDescending(x => x.CreatedAt)
                .Take(3)
                .Select(x => new
                {
                    x.FullName,
                    x.Phone,
                    x.Status,
                    x.CreatedAt
                })
                .ToListAsync();

            return rows
                .Select(x => new AdminHomeActivityResponse
                {
                    Type = "consultation",
                    Title = "Tư vấn mới: " + x.FullName,
                    Description = "Số điện thoại " + x.Phone + " đang ở trạng thái " + x.Status + ".",
                    Url = Url.Action("Index", "Consultation", new { area = "Admin" }) ?? "",
                    CreatedAt = x.CreatedAt
                })
                .ToList();
        }

        private async Task<AdminHomeSystemStatusResponse> BuildSystemStatusAsync(DateTime monthStart, DateOnly today)
        {
            var lastThirtyDays = today.AddDays(-30);

            var sessionRows = await _context.ClassSessions
                .AsNoTracking()
                .Where(x => x.StudyDate >= lastThirtyDays && x.StudyDate <= today)
                .Select(x => new
                {
                    x.IsAttendanceTaken
                })
                .ToListAsync();

            var feeRows = await _context.StudentCourseFees
                .AsNoTracking()
                .Select(x => new
                {
                    x.TotalAmount,
                    x.PaidAmount,
                    x.Status
                })
                .ToListAsync();

            var totalCourses = await _context.Courses
                .AsNoTracking()
                .CountAsync();

            var updatedCourses = totalCourses == 0
                ? 0
                : await _context.Courses
                    .AsNoTracking()
                    .CountAsync(x =>
                        (x.UpdatedAt.HasValue && x.UpdatedAt.Value >= monthStart) ||
                        (x.CreatedAt.HasValue && x.CreatedAt.Value >= monthStart));

            var pendingConsultations = await _context.Consultations
                .AsNoTracking()
                .CountAsync(x => x.Status == "New");

            var unreadReports = await _context.TeacherReports
                .AsNoTracking()
                .CountAsync(x => !x.IsRead);

            var unpaidFees = feeRows.Count(x => x.Status != "Paid" && x.PaidAmount < x.TotalAmount);

            var draftPosts = await _context.Posts
                .AsNoTracking()
                .CountAsync(x => x.Status == "Draft");

            var plannedClasses = await _context.Classes
                .AsNoTracking()
                .CountAsync(x => x.Status == "Pending" || x.Status == "Upcoming");

            var attendancePercent = CalculateRatio(
                sessionRows.Count(x => x.IsAttendanceTaken),
                sessionRows.Count);

            var tuitionPercent = CalculateRatio(
                feeRows.Sum(x => x.PaidAmount),
                feeRows.Sum(x => x.TotalAmount));

            var contentPercent = CalculateRatio(updatedCourses, totalCourses);
            var isHealthy = attendancePercent >= 70 && tuitionPercent >= 60;

            return new AdminHomeSystemStatusResponse
            {
                AttendanceLogPercent = attendancePercent,
                TuitionCollectionPercent = tuitionPercent,
                ContentUpdatePercent = contentPercent,
                PendingItems = pendingConsultations + unreadReports + unpaidFees,
                DraftItems = draftPosts + plannedClasses,
                StatusText = isHealthy ? "Ổn định" : "Cần theo dõi",
                IsHealthy = isHealthy
            };
        }

        private static decimal CalculatePercent(decimal current, decimal previous)
        {
            if (previous <= 0)
            {
                return current > 0 ? 100m : 0m;
            }

            return Math.Round((current - previous) * 100m / previous, 1);
        }

        private static int CalculateRatio(decimal part, decimal total)
        {
            if (total <= 0)
            {
                return 0;
            }

            var percent = (int)Math.Round(part * 100m / total, 0);
            return Math.Max(0, Math.Min(100, percent));
        }

        private static string FormatMoney(decimal value)
        {
            return value.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + " đ";
        }

        private static string BuildQuarterText(DateTime value)
        {
            var quarter = ((value.Month - 1) / 3) + 1;
            return "Q" + quarter + " " + value.Year;
        }

        private static string BuildRelativeTimeText(DateTime value)
        {
            var span = DateTime.Now - value;
            if (span.TotalMinutes < 1)
            {
                return "Vừa xong";
            }

            if (span.TotalMinutes < 60)
            {
                return Math.Max(1, (int)span.TotalMinutes) + " phút trước";
            }

            if (span.TotalHours < 24)
            {
                return Math.Max(1, (int)span.TotalHours) + " giờ trước";
            }

            if (span.TotalDays < 7)
            {
                return Math.Max(1, (int)span.TotalDays) + " ngày trước";
            }

            return value.ToString("dd/MM/yyyy");
        }
    }
}
