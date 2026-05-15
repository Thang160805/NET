using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Teacher.Models.Profile;
using TTTA.Models;
using TTTA.Utilities;
using Microsoft.AspNetCore.Hosting;

namespace TTTA.Areas.Teacher.Controllers
{
    [Area("Teacher")]
    public class ProfileController : Controller
    {
        private readonly DataContext _context;
        private readonly IWebHostEnvironment _environment;
        public ProfileController(DataContext dataContext, IWebHostEnvironment webHostEnvironment)
        {
            _context = dataContext;
            _environment = webHostEnvironment;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var teacher = await GetCurrentTeacherAsync();
            if (teacher == null)
            {
                return RedirectToAction("Index", "Login");
            }

            var model = await BuildProfileViewModelAsync(teacher);
            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> EditProfile()
        {
            var teacher = await GetCurrentTeacherAsync();
            if (teacher == null)
            {
                return RedirectToAction("Index", "Login");
            }

            var model = await BuildEditProfileResponseAsync(teacher);
            return View(model);
        }

        [HttpPost]
        [AutoValidateAntiforgeryToken]
        public async Task<IActionResult> EditProfile(TeacherProfileEditRequest request)
        {
            var teacher = await GetCurrentTeacherAsync(false);
            if (teacher == null)
            {
                return RedirectToAction("Index", "Login");
            }

            if (string.IsNullOrWhiteSpace(request.FullName))
            {
                TempData["ToastMessage"] = "Họ và tên không được để trống.";
                TempData["ToastType"] = "error";
                return View(await BuildEditProfileResponseFromRequestAsync(teacher, request));
            }

            if (string.IsNullOrWhiteSpace(request.Email))
            {
                TempData["ToastMessage"] = "Email không được để trống.";
                TempData["ToastType"] = "error";
                return View(await BuildEditProfileResponseFromRequestAsync(teacher, request));
            }

            var emailExists = await _context.Users
                .AsNoTracking()
                .AnyAsync(u => u.Email == request.Email.Trim() && u.Id != teacher.UserId);

            if (emailExists)
            {
                TempData["ToastMessage"] = "Email đã được sử dụng bởi tài khoản khác.";
                TempData["ToastType"] = "error";
                return View(await BuildEditProfileResponseFromRequestAsync(teacher, request));
            }

            var teacherToUpdate = await _context.Teachers
                .Include(t => t.User)
                .FirstOrDefaultAsync(t => t.Id == teacher.Id);

            if (teacherToUpdate == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy thông tin giáo viên để cập nhật.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index));
            }

            teacherToUpdate.User.FullName = request.FullName.Trim();
            teacherToUpdate.User.Email = request.Email.Trim();
            teacherToUpdate.User.Phone = request.Phone?.Trim() ?? "";
            teacherToUpdate.User.Address = request.Address?.Trim() ?? "";
            if (request.AvatarFile != null && request.AvatarFile.Length > 0)
            {
                var teacherImageFolder = Path.Combine(_environment.WebRootPath, "Images", "Teacher");
                if (!Directory.Exists(teacherImageFolder))
                {
                    Directory.CreateDirectory(teacherImageFolder);
                }

                var extension = Path.GetExtension(request.AvatarFile.FileName);
                var fileName = "teacher_" + teacherToUpdate.Id + "_" + DateTime.Now.ToString("yyyyMMddHHmmss") + extension;
                var filePath = Path.Combine(teacherImageFolder, fileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await request.AvatarFile.CopyToAsync(stream);
                }

                teacherToUpdate.User.Avatar = "/Images/Teacher/" + fileName;
            }

            if (request.BirthDate.HasValue)
            {
                teacherToUpdate.User.BirthOfDate = request.BirthDate.Value;
            }

            var now = DateTime.Now;
            teacherToUpdate.User.UpdatedAt = now;
            teacherToUpdate.UpdatedAt = now;

            await _context.SaveChangesAsync();

            HttpContext.Session.SetString("TeacherFullName", teacherToUpdate.User.FullName ?? "");
            HttpContext.Session.SetString("TeacherAvatar", teacherToUpdate.User.Avatar ?? "");

            TempData["ToastMessage"] = "Cập nhật thông tin cá nhân thành công.";
            TempData["ToastType"] = "success";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> ChangePassword()
        {
            var teacher = await GetCurrentTeacherAsync();
            if (teacher == null)
            {
                return RedirectToAction("Index", "Login");
            }

            var model = BuildChangePasswordResponse(teacher);
            return View(model);
        }

        [HttpPost]
        [AutoValidateAntiforgeryToken]
        public async Task<IActionResult> ChangePassword(TeacherChangePasswordRequest request)
        {
            var teacher = await GetCurrentTeacherAsync(false);
            if (teacher == null)
            {
                return RedirectToAction("Index", "Login");
            }

            if (string.IsNullOrWhiteSpace(request.CurrentPassword) ||
                string.IsNullOrWhiteSpace(request.NewPassword) ||
                string.IsNullOrWhiteSpace(request.ConfirmPassword))
            {
                TempData["ToastMessage"] = "Vui lòng nhập đầy đủ thông tin đổi mật khẩu.";
                TempData["ToastType"] = "error";
                return View(BuildChangePasswordResponse(teacher));
            }

            var currentPasswordHash = Function.MD5Password(request.CurrentPassword);
            if (teacher.User.Password != currentPasswordHash)
            {
                TempData["ToastMessage"] = "Mật khẩu hiện tại không chính xác.";
                TempData["ToastType"] = "error";
                return View(BuildChangePasswordResponse(teacher));
            }

            if (request.NewPassword != request.ConfirmPassword)
            {
                TempData["ToastMessage"] = "Mật khẩu xác nhận không khớp.";
                TempData["ToastType"] = "error";
                return View(BuildChangePasswordResponse(teacher));
            }

            var teacherToUpdate = await _context.Teachers
                .Include(t => t.User)
                .FirstOrDefaultAsync(t => t.Id == teacher.Id);

            if (teacherToUpdate == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy thông tin giáo viên để cập nhật mật khẩu.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index));
            }

            teacherToUpdate.User.Password = Function.MD5Password(request.NewPassword);
            teacherToUpdate.User.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();

            TempData["ToastMessage"] = "Đổi mật khẩu thành công.";
            TempData["ToastType"] = "success";
            return RedirectToAction(nameof(Index));
        }

        private async Task<TeacherProfileViewModel> BuildProfileViewModelAsync(Teachers teacher)
        {
            var profileData = await BuildProfileDataAsync(teacher);

            return new TeacherProfileViewModel
            {
                Summary = new TeacherProfileSummaryResponse
                {
                    TeacherCode = "GV" + teacher.Id.ToString("000"),
                    ExperienceText = BuildExperienceText(teacher.JoinDate),
                    ManagedClasses = profileData.ClassRows.Select(x => x.ClassId).Distinct().Count(),
                    ManagedLevels = profileData.DistinctLevels.Count == 0 ? "Chưa có lớp phụ trách" : string.Join(", ", profileData.DistinctLevels),
                    MainShiftName = profileData.ShiftSummary.ShiftName,
                    MainShiftTime = profileData.ShiftSummary.TimeRange
                },
                Detail = new TeacherProfileDetailResponse
                {
                    TeacherId = teacher.Id,
                    FullName = teacher.User.FullName,
                    Initials = BuildInitials(teacher.User.FullName),
                    Avatar = teacher.User.Avatar ?? "",
                    Email = teacher.User.Email,
                    Phone = teacher.User.Phone,
                    Address = teacher.User.Address,
                    Username = teacher.User.Username ?? "",
                    TeacherCode = "GV" + teacher.Id.ToString("000"),
                    StatusText = BuildStatusText(teacher.Status, teacher.User.IsActive),
                    StatusClass = BuildStatusClass(teacher.Status, teacher.User.IsActive),
                    Specialization = string.IsNullOrWhiteSpace(teacher.Specialization) ? "Chưa cập nhật" : teacher.Specialization,
                    JoinDateText = teacher.JoinDate.ToString("dd/MM/yyyy"),
                    BirthDateText = teacher.User.BirthOfDate.ToString("dd/MM/yyyy"),
                    HourlyRateText = "Theo khóa học",
                    ClassLevelSummary = profileData.DistinctLevels.Count == 0 ? "Chưa có lớp phụ trách" : string.Join(", ", profileData.DistinctLevels),
                    ClassNameSummary = profileData.DistinctCourseNames.Count == 0 ? "Chưa có lớp phụ trách" : string.Join(", ", profileData.DistinctCourseNames),
                    MainShiftName = profileData.ShiftSummary.ShiftName,
                    MainShiftTime = profileData.ShiftSummary.TimeRange
                }
            };
        }

        private async Task<TeacherProfileEditResponse> BuildEditProfileResponseAsync(Teachers teacher)
        {
            var profileData = await BuildProfileDataAsync(teacher);

            return new TeacherProfileEditResponse
            {
                TeacherId = teacher.Id,
                TeacherCode = "GV" + teacher.Id.ToString("000"),
                FullName = teacher.User.FullName,
                Email = teacher.User.Email,
                Phone = teacher.User.Phone,
                Address = teacher.User.Address,
                BirthDateValue = teacher.User.BirthOfDate.ToString("yyyy-MM-dd"),
                Avatar = teacher.User.Avatar ?? "",
                StatusText = BuildStatusText(teacher.Status, teacher.User.IsActive),
                Specialization = string.IsNullOrWhiteSpace(teacher.Specialization) ? "Chưa cập nhật" : teacher.Specialization,
                MainShiftTime = profileData.ShiftSummary.TimeRange
            };
        }

        private async Task<TeacherProfileEditResponse> BuildEditProfileResponseFromRequestAsync(Teachers teacher, TeacherProfileEditRequest request)
        {
            var profileData = await BuildProfileDataAsync(teacher);

            return new TeacherProfileEditResponse
            {
                TeacherId = teacher.Id,
                TeacherCode = "GV" + teacher.Id.ToString("000"),
                FullName = request.FullName,
                Email = request.Email,
                Phone = request.Phone,
                Address = request.Address,
                BirthDateValue = request.BirthDate.HasValue ? request.BirthDate.Value.ToString("yyyy-MM-dd") : "",
                Avatar = teacher.User.Avatar ?? "",
                StatusText = BuildStatusText(teacher.Status, teacher.User.IsActive),
                Specialization = string.IsNullOrWhiteSpace(teacher.Specialization) ? "Chưa cập nhật" : teacher.Specialization,
                MainShiftTime = profileData.ShiftSummary.TimeRange
            };
        }

        private TeacherChangePasswordResponse BuildChangePasswordResponse(Teachers teacher)
        {
            return new TeacherChangePasswordResponse
            {
                TeacherId = teacher.Id,
                TeacherCode = "GV" + teacher.Id.ToString("000"),
                FullName = teacher.User.FullName,
                Username = teacher.User.Username ?? "",
                Email = teacher.User.Email,
                StatusText = BuildStatusText(teacher.Status, teacher.User.IsActive)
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

        private async Task<TeacherProfileDataResult> BuildProfileDataAsync(Teachers teacher)
        {
            var classRows = await _context.Classes
                .AsNoTracking()
                .Where(classes => classes.TeacherId == teacher.Id)
                .Join(
                    _context.Courses.AsNoTracking(),
                    classes => classes.CourseId,
                    course => course.Id,
                    (classes, course) => new TeacherProfileClassResponse
                    {
                        ClassId = classes.Id,
                        CourseId = classes.CourseId,
                        CourseName = course.CourseName,
                        LevelName = course.Level,
                        Status = classes.Status
                    })
                .ToListAsync();

            var classIds = classRows
                .Select(x => x.ClassId)
                .Distinct()
                .ToList();

            var scheduleRows = classIds.Count == 0
                ? new List<TeacherProfileScheduleResponse>()
                : await _context.Classes
                    .AsNoTracking()
                    .Where(cs => classIds.Contains(cs.Id))
                    .Join(
                        _context.CourseSchedules.AsNoTracking(),
                        classes => classes.ScheduleGroupId,
                        courseSchedule => courseSchedule.ScheduleGroupId,
                        (classes, courseSchedule) => new TeacherProfileScheduleResponse
                        {
                            ClassId = classes.Id,
                            DayOfWeek = courseSchedule.DayOfWeek,
                            StartTime = courseSchedule.StartTime,
                            EndTime = courseSchedule.EndTime
                        })
                    .ToListAsync();

            var distinctLevels = classRows
                .Select(x => x.LevelName)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .OrderBy(x => x)
                .ToList();

            var distinctCourseNames = classRows
                .Select(x => x.CourseName)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .OrderBy(x => x)
                .ToList();

            return new TeacherProfileDataResult
            {
                ClassRows = classRows,
                DistinctLevels = distinctLevels,
                DistinctCourseNames = distinctCourseNames,
                ShiftSummary = BuildShiftSummary(scheduleRows)
            };
        }

        private static string BuildExperienceText(DateOnly joinDate)
        {
            var today = DateOnly.FromDateTime(DateTime.Now);
            var totalMonths = ((today.Year - joinDate.Year) * 12) + today.Month - joinDate.Month;
            if (today.Day < joinDate.Day)
            {
                totalMonths--;
            }

            if (totalMonths < 12)
            {
                return Math.Max(totalMonths, 0) + " tháng";
            }

            var years = totalMonths / 12;
            return years + " năm";
        }

        private static string BuildInitials(string fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName))
            {
                return "GV";
            }

            var parts = fullName
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Take(2)
                .Select(x => char.ToUpperInvariant(x[0]).ToString());

            return string.Join("", parts);
        }

        private static string BuildStatusText(string? teacherStatus, bool? isActive)
        {
            if (isActive == false)
            {
                return "Tạm ngưng";
            }

            return teacherStatus switch
            {
                "Active" => "Đang hoạt động",
                "Inactive" => "Tạm ngưng",
                _ => "Đang hoạt động"
            };
        }

        private static string BuildStatusClass(string? teacherStatus, bool? isActive)
        {
            if (isActive == false || teacherStatus == "Inactive")
            {
                return "border-amber-100 bg-amber-50 text-amber-700";
            }

            return "border-emerald-100 bg-emerald-50 text-emerald-700";
        }

        private static TeacherProfileShiftResponse BuildShiftSummary(List<TeacherProfileScheduleResponse> schedules)
        {
            if (schedules == null || schedules.Count == 0)
            {
                return new TeacherProfileShiftResponse
                {
                    ShiftName = "Chưa có lịch",
                    TimeRange = "Chưa xác định"
                };
            }

            var averageStartHour = schedules.Average(x => x.StartTime.Hour + (x.StartTime.Minute / 60.0));
            var shiftName = averageStartHour switch
            {
                < 12 => "Sáng",
                < 18 => "Chiều",
                _ => "Tối"
            };

            var earliest = schedules.Min(x => x.StartTime);
            var latest = schedules.Max(x => x.EndTime);

            return new TeacherProfileShiftResponse
            {
                ShiftName = shiftName,
                TimeRange = earliest.ToString("HH:mm") + " - " + latest.ToString("HH:mm")
            };
        }

        private sealed class TeacherProfileDataResult
        {
            public List<TeacherProfileClassResponse> ClassRows { get; set; } = new List<TeacherProfileClassResponse>();
            public List<string> DistinctLevels { get; set; } = new List<string>();
            public List<string> DistinctCourseNames { get; set; } = new List<string>();
            public TeacherProfileShiftResponse ShiftSummary { get; set; } = new TeacherProfileShiftResponse();
        }
    }
}
