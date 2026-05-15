using System.IO;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Student.Models.Profile;
using TTTA.Models;
using TTTA.Utilities;
using Microsoft.AspNetCore.Hosting;

namespace TTTA.Areas.Student.Controllers
{
    [Area("Student")]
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
            var user = await GetCurrentStudentUserAsync();
            if (user == null)
            {
                return RedirectToAction("Login", "Account", new { area = "" });
            }

            var model = await BuildProfileViewModelAsync(user);
            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> EditProfile()
        {
            var user = await GetCurrentStudentUserAsync();
            if (user == null)
            {
                return RedirectToAction("Login", "Account", new { area = "" });
            }

            var model = await BuildEditProfileResponseAsync(user);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditProfile(StudentProfileEditRequest request)
        {
            var user = await GetCurrentStudentUserAsync(false);
            if (user == null)
            {
                return RedirectToAction("Login", "Account", new { area = "" });
            }

            if (string.IsNullOrWhiteSpace(request.FullName))
            {
                TempData["ToastMessage"] = "Họ và tên không được để trống.";
                TempData["ToastType"] = "error";
                return View(await BuildEditProfileResponseFromRequestAsync(user, request));
            }

            if (string.IsNullOrWhiteSpace(request.Email))
            {
                TempData["ToastMessage"] = "Email không được để trống.";
                TempData["ToastType"] = "error";
                return View(await BuildEditProfileResponseFromRequestAsync(user, request));
            }

            var emailExists = await _context.Users
                .AsNoTracking()
                .AnyAsync(t => t.Email == request.Email.Trim() && t.Id != user.Id);

            if (emailExists)
            {
                TempData["ToastMessage"] = "Email đã được sử dụng bởi tài khoản khác.";
                TempData["ToastType"] = "error";
                return View(await BuildEditProfileResponseFromRequestAsync(user, request));
            }

            user.FullName = request.FullName.Trim();
            user.Email = request.Email.Trim();
            user.Phone = request.Phone?.Trim() ?? "";
            user.Address = request.Address?.Trim() ?? "";

            if (request.BirthDate.HasValue)
            {
                user.BirthOfDate = request.BirthDate.Value;
            }

            if (request.AvatarFile != null && request.AvatarFile.Length > 0)
            {
                var studentImageFolder = Path.Combine(_environment.WebRootPath, "Images", "Student");
                if (!Directory.Exists(studentImageFolder))
                {
                    Directory.CreateDirectory(studentImageFolder);
                }

                var extension = Path.GetExtension(request.AvatarFile.FileName);
                var fileName = "student_" + user.Id + "_" + DateTime.Now.ToString("yyyyMMddHHmmss") + extension;
                var filePath = Path.Combine(studentImageFolder, fileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await request.AvatarFile.CopyToAsync(stream);
                }

                user.Avatar = "/Images/Student/" + fileName;
            }

            var now = DateTime.Now;
            user.UpdatedAt = now;

            var studentToUpdate = await _context.Students.FirstOrDefaultAsync(t => t.UserId == user.Id);
            if (studentToUpdate != null)
            {
                studentToUpdate.UpdatedAt = now;
            }

            await _context.SaveChangesAsync();

            HttpContext.Session.SetString("StudentFullName", user.FullName ?? "");
            HttpContext.Session.SetString("StudentAvatar", user.Avatar ?? "");

            TempData["ToastMessage"] = "Cập nhật thông tin cá nhân thành công.";
            TempData["ToastType"] = "success";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> EditParent()
        {
            var user = await GetCurrentStudentUserAsync();
            if (user == null)
            {
                return RedirectToAction("Login", "Account", new { area = "" });
            }

            var model = await BuildParentProfileResponseAsync(user);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditParent(StudentParentProfileRequest request)
        {
            var user = await GetCurrentStudentUserAsync(false);
            if (user == null)
            {
                return RedirectToAction("Login", "Account", new { area = "" });
            }

            if (string.IsNullOrWhiteSpace(request.ParentFullName))
            {
                TempData["ToastMessage"] = "Họ tên phụ huynh không được để trống.";
                TempData["ToastType"] = "error";
                return View(await BuildParentProfileResponseFromRequestAsync(user, request));
            }

            if (string.IsNullOrWhiteSpace(request.ParentPhone))
            {
                TempData["ToastMessage"] = "Số điện thoại phụ huynh không được để trống.";
                TempData["ToastType"] = "error";
                return View(await BuildParentProfileResponseFromRequestAsync(user, request));
            }

            var now = DateTime.Now;
            var student = await _context.Students.FirstOrDefaultAsync(t => t.UserId == user.Id);
            Parents? parent = null;

            if (student != null && student.ParentId.HasValue)
            {
                parent = await _context.Parents.FirstOrDefaultAsync(t => t.Id == student.ParentId);
            }

            if (parent == null)
            {
                parent = new Parents
                {
                    CreatedAt = now
                };

                _context.Parents.Add(parent);
                await _context.SaveChangesAsync();
            }

            if (student == null)
            {
                student = new Students
                {
                    UserId = user.Id,
                    ParentId = parent.Id,
                    Status = "Inactive",
                    CreatedAt = now
                };

                _context.Students.Add(student);
            }
            else
            {
                student.ParentId = parent.Id;
            }

            parent.FullName = request.ParentFullName.Trim();
            parent.Phone = request.ParentPhone.Trim();
            parent.Email = request.ParentEmail?.Trim() ?? "";
            parent.Relationship = request.Relationship?.Trim() ?? "";
            parent.Address = request.ParentAddress?.Trim() ?? "";
            parent.UpdatedAt = now;
            student.UpdatedAt = now;

            await _context.SaveChangesAsync();

            TempData["ToastMessage"] = "Cập nhật thông tin phụ huynh thành công.";
            TempData["ToastType"] = "success";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> ChangePassword()
        {
            var user = await GetCurrentStudentUserAsync();
            if (user == null)
            {
                return RedirectToAction("Login", "Account", new { area = "" });
            }

            var model = await BuildChangePasswordResponseAsync(user);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(StudentChangePasswordRequest request)
        {
            var user = await GetCurrentStudentUserAsync(false);
            if (user == null)
            {
                return RedirectToAction("Login", "Account", new { area = "" });
            }

            if (string.IsNullOrWhiteSpace(request.CurrentPassword) ||
                string.IsNullOrWhiteSpace(request.NewPassword) ||
                string.IsNullOrWhiteSpace(request.ConfirmPassword))
            {
                TempData["ToastMessage"] = "Vui lòng nhập đầy đủ thông tin đổi mật khẩu.";
                TempData["ToastType"] = "error";
                return View(await BuildChangePasswordResponseAsync(user));
            }

            var currentPasswordHash = Function.MD5Password(request.CurrentPassword);
            if (user.Password != currentPasswordHash)
            {
                TempData["ToastMessage"] = "Mật khẩu hiện tại không chính xác.";
                TempData["ToastType"] = "error";
                return View(await BuildChangePasswordResponseAsync(user));
            }

            if (request.NewPassword != request.ConfirmPassword)
            {
                TempData["ToastMessage"] = "Mật khẩu xác nhận không khớp.";
                TempData["ToastType"] = "error";
                return View(await BuildChangePasswordResponseAsync(user));
            }

            user.Password = Function.MD5Password(request.NewPassword);
            user.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            TempData["ToastMessage"] = "Đổi mật khẩu thành công.";
            TempData["ToastType"] = "success";
            return RedirectToAction(nameof(Index));
        }

        private async Task<Users?> GetCurrentStudentUserAsync(bool asNoTracking = true)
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

            IQueryable<Users> query = _context.Users;
            if (asNoTracking)
            {
                query = query.AsNoTracking();
            }

            var user = await query.FirstOrDefaultAsync(t => t.Id == studentUserId && t.Role == "Student");
            if (user == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy tài khoản học viên.";
                TempData["ToastType"] = "error";
            }

            return user;
        }

        private async Task<StudentChangePasswordResponse> BuildChangePasswordResponseAsync(Users user)
        {
            var student = await _context.Students
                .AsNoTracking()
                .Where(t => t.UserId == user.Id)
                .Select(t => new
                {
                    Id = (long?)t.Id,
                    t.CreatedAt
                })
                .FirstOrDefaultAsync();

            return new StudentChangePasswordResponse
            {
                UserId = user.Id,
                StudentCode = FormatStudentCode(student?.Id, student?.CreatedAt),
                FullName = user.FullName,
                Username = user.Username ?? "",
                Email = user.Email,
                StatusText = user.IsActive == true ? "Đang hoạt động" : "Tạm ngưng"
            };
        }

        private async Task<StudentProfileViewModel> BuildProfileViewModelAsync(Users user)
        {
            var student = await _context.Students
                .AsNoTracking()
                .Include(t => t.Parent)
                .FirstOrDefaultAsync(t => t.UserId == user.Id);

            var currentClassCount = student == null
                ? 0
                : await GetCurrentClassCountAsync(student.Id);
            var studentCode = FormatStudentCode(student?.Id, student?.CreatedAt);
            var statusText = BuildStatusText(student?.Status, user.IsActive);
            var statusClass = BuildStatusClass(student?.Status, user.IsActive);

            return new StudentProfileViewModel
            {
                Summary = new StudentProfileSummaryResponse
                {
                    StudentCode = studentCode,
                    StatusText = statusText,
                    StatusClass = statusClass,
                    StatusDescription = BuildStatusDescription(student?.Status, user.IsActive),
                    CurrentClassCount = currentClassCount,
                    CurrentClassDescription = currentClassCount == 0
                        ? "Chưa có lớp theo kế hoạch học tập"
                        : "Đang tham gia " + currentClassCount + " lớp theo kế hoạch học tập",
                    PrimaryContact = ResolvePrimaryContact(user.Phone, student?.Parent?.Phone)
                },
                Detail = new StudentProfileDetailResponse
                {
                    StudentId = student?.Id,
                    UserId = user.Id,
                    StudentCode = studentCode,
                    FullName = DisplayText(user.FullName),
                    Initials = BuildInitials(user.FullName),
                    Username = user.Username ?? "",
                    Avatar = user.Avatar ?? "",
                    Email = DisplayText(user.Email),
                    Phone = DisplayText(user.Phone),
                    Address = DisplayText(user.Address),
                    BirthDateValue = user.BirthOfDate == default ? "" : user.BirthOfDate.ToString("yyyy-MM-dd"),
                    BirthDateText = user.BirthOfDate == default ? "Chưa cập nhật" : user.BirthOfDate.ToString("dd/MM/yyyy"),
                    Level = DisplayText(student?.Level),
                    StatusText = statusText,
                    StatusClass = statusClass,
                    LearningModeText = "Học trực tiếp tại trung tâm",
                    ParentFullName = DisplayText(student?.Parent?.FullName),
                    ParentPhone = DisplayText(student?.Parent?.Phone),
                    ParentEmail = DisplayText(student?.Parent?.Email),
                    ParentRelationship = DisplayText(student?.Parent?.Relationship),
                    ParentAddress = DisplayText(student?.Parent?.Address)
                }
            };
        }

        private async Task<StudentProfileEditResponse> BuildEditProfileResponseAsync(Users user)
        {
            var student = await _context.Students
                .AsNoTracking()
                .Where(t => t.UserId == user.Id)
                .Select(t => new
                {
                    Id = (long?)t.Id,
                    t.CreatedAt,
                    t.Status
                })
                .FirstOrDefaultAsync();

            return new StudentProfileEditResponse
            {
                StudentCode = FormatStudentCode(student?.Id, student?.CreatedAt),
                FullName = user.FullName,
                Email = user.Email,
                Phone = user.Phone,
                Address = user.Address,
                BirthDateValue = user.BirthOfDate == default ? "" : user.BirthOfDate.ToString("yyyy-MM-dd"),
                Avatar = user.Avatar ?? "",
                StatusText = BuildStatusText(student?.Status, user.IsActive)
            };
        }

        private async Task<StudentProfileEditResponse> BuildEditProfileResponseFromRequestAsync(Users user, StudentProfileEditRequest request)
        {
            var model = await BuildEditProfileResponseAsync(user);

            model.FullName = request.FullName ?? "";
            model.Email = request.Email ?? "";
            model.Phone = request.Phone ?? "";
            model.Address = request.Address ?? "";
            model.BirthDateValue = request.BirthDate.HasValue ? request.BirthDate.Value.ToString("yyyy-MM-dd") : "";

            return model;
        }

        private async Task<StudentParentProfileResponse> BuildParentProfileResponseAsync(Users user)
        {
            var student = await _context.Students
                .AsNoTracking()
                .Include(t => t.Parent)
                .FirstOrDefaultAsync(t => t.UserId == user.Id);

            return new StudentParentProfileResponse
            {
                StudentCode = FormatStudentCode(student?.Id, student?.CreatedAt),
                StudentName = user.FullName,
                ParentFullName = student?.Parent?.FullName ?? "",
                ParentPhone = student?.Parent?.Phone ?? "",
                ParentEmail = student?.Parent?.Email ?? "",
                Relationship = student?.Parent?.Relationship ?? "",
                ParentAddress = student?.Parent?.Address ?? ""
            };
        }

        private async Task<StudentParentProfileResponse> BuildParentProfileResponseFromRequestAsync(Users user, StudentParentProfileRequest request)
        {
            var model = await BuildParentProfileResponseAsync(user);

            model.ParentFullName = request.ParentFullName ?? "";
            model.ParentPhone = request.ParentPhone ?? "";
            model.ParentEmail = request.ParentEmail ?? "";
            model.Relationship = request.Relationship ?? "";
            model.ParentAddress = request.ParentAddress ?? "";

            return model;
        }

        private async Task<StudentProfileViewModel> BuildProfileViewModelFromRequestAsync(Users user, StudentProfileEditRequest request)
        {
            var model = await BuildProfileViewModelAsync(user);

            model.Detail.FullName = request.FullName ?? "";
            model.Detail.Email = request.Email ?? "";
            model.Detail.Phone = request.Phone ?? "";
            model.Detail.Address = request.Address ?? "";
            model.Detail.BirthDateText = request.BirthDate.HasValue
                ? request.BirthDate.Value.ToString("dd/MM/yyyy")
                : "Chưa cập nhật";
            model.Detail.BirthDateValue = request.BirthDate.HasValue
                ? request.BirthDate.Value.ToString("yyyy-MM-dd")
                : "";

            return model;
        }

        private async Task<int> GetCurrentClassCountAsync(long studentId)
        {
            var activeClassIds = await _context.Enrollments
                .AsNoTracking()
                .Where(t =>
                    t.StudentId == studentId &&
                    t.Status != "Inactive" &&
                    t.Status != "Cancelled")
                .Select(t => t.ClassId)
                .Distinct()
                .ToListAsync();

            if (activeClassIds.Count > 0)
            {
                return activeClassIds.Count;
            }

            var registeredScheduleGroupIds = await _context.CourseRegistrations
                .AsNoTracking()
                .Where(t => t.StudentId == studentId && t.Status != "Cancelled")
                .Select(t => t.CourseScheduleGroupId)
                .Distinct()
                .ToListAsync();

            return registeredScheduleGroupIds.Count;
        }

        private static string FormatStudentCode(long? studentId, DateTime? createdAt)
        {
            if (!studentId.HasValue)
            {
                return "Chưa tạo hồ sơ";
            }

            var year = (createdAt ?? DateTime.Now).Year;
            return "HV" + year + studentId.Value.ToString("000");
        }

        private static string ResolvePrimaryContact(string? studentPhone, string? parentPhone)
        {
            if (!string.IsNullOrWhiteSpace(studentPhone))
            {
                return studentPhone.Trim();
            }

            if (!string.IsNullOrWhiteSpace(parentPhone))
            {
                return parentPhone.Trim();
            }

            return "Chưa cập nhật";
        }

        private static string DisplayText(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? "Chưa cập nhật" : value.Trim();
        }

        private static string BuildInitials(string fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName))
            {
                return "HV";
            }

            var parts = fullName
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Take(2)
                .Select(t => char.ToUpperInvariant(t[0]).ToString());

            return string.Join("", parts);
        }

        private static string BuildStatusText(string? studentStatus, bool? isActive)
        {
            if (isActive == false)
            {
                return "Tạm ngưng";
            }

            return studentStatus switch
            {
                "Active" => "Đang học",
                "Inactive" => "Chờ xếp lớp",
                _ => string.IsNullOrWhiteSpace(studentStatus) ? "Chưa tạo hồ sơ" : studentStatus
            };
        }

        private static string BuildStatusClass(string? studentStatus, bool? isActive)
        {
            if (isActive == false)
            {
                return "border-amber-100 bg-amber-50 text-amber-700";
            }

            return studentStatus switch
            {
                "Active" => "border-emerald-100 bg-emerald-50 text-emerald-700",
                "Inactive" => "border-blue-100 bg-blue-50 text-blue-700",
                _ => "border-slate-200 bg-slate-100 text-slate-600"
            };
        }

        private static string BuildStatusDescription(string? studentStatus, bool? isActive)
        {
            if (isActive == false)
            {
                return "Tài khoản học viên đang tạm ngưng";
            }

            return studentStatus switch
            {
                "Active" => "Hồ sơ hiện đang hoạt động bình thường",
                "Inactive" => "Hồ sơ đang chờ xếp lớp chính thức",
                _ => "Tài khoản chưa có hồ sơ học viên"
            };
        }
    }
}
