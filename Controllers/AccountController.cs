using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TTTA.Models;
using TTTA.Models.Student;
using TTTA.Utilities;

namespace TTTA.Controllers
{
    public class AccountController : Controller
    {
        private readonly DataContext _context;

        public AccountController(DataContext dataContext)
        {
            _context = dataContext;
        }

        [HttpGet]
        public IActionResult Login()
        {
            var role = HttpContext.Session.GetString("StudentRole");
            if (role == "Student")
            {
                return RedirectToAction("Index", "Dashboard", new { area = "Student" });
            }

            return View(new LoginStudentRequest());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginStudentRequest loginStudentRequest)
        {
            if (string.IsNullOrWhiteSpace(loginStudentRequest.Username) || string.IsNullOrWhiteSpace(loginStudentRequest.Password))
            {
                TempData["ToastMessage"] = "Vui lòng nhập tên đăng nhập và mật khẩu.";
                TempData["ToastType"] = "error";
                return View(loginStudentRequest);
            }

            string password = Function.MD5Password(loginStudentRequest.Password);
            var user = await _context.Users
                .Include(u => u.Student)
                .FirstOrDefaultAsync(u =>
                    u.Username == loginStudentRequest.Username &&
                    u.Password == password &&
                    u.Role == "Student");

            if (user == null)
            {
                TempData["ToastMessage"] = "Sai tài khoản hoặc mật khẩu.";
                TempData["ToastType"] = "error";
                return View(loginStudentRequest);
            }

            HttpContext.Session.SetString("StudentId", user.Id.ToString());
            HttpContext.Session.SetString("StudentUsername", user.Username ?? "");
            HttpContext.Session.SetString("StudentFullName", user.FullName ?? "");
            HttpContext.Session.SetString("StudentRole", user.Role ?? "");
            HttpContext.Session.SetString("StudentAvatar", user.Avatar ?? "");

            TempData["ToastMessage"] = "Đăng nhập thành công.";
            TempData["ToastType"] = "success";
            return RedirectToAction("Index", "Dashboard", new { area = "Student" });
        }

        [HttpGet]
        public IActionResult Register()
        {
            return View(new RegisterRequest());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterRequest registerRequest)
        {
            if (string.IsNullOrWhiteSpace(registerRequest.FullName) ||
                string.IsNullOrWhiteSpace(registerRequest.Username) ||
                string.IsNullOrWhiteSpace(registerRequest.Email) ||
                string.IsNullOrWhiteSpace(registerRequest.Password) ||
                string.IsNullOrWhiteSpace(registerRequest.Address))
            {
                TempData["ToastMessage"] = "Vui lòng nhập đầy đủ thông tin bắt buộc.";
                TempData["ToastType"] = "error";
                return View(registerRequest);
            }

            if (registerRequest.BirthOfDate == default)
            {
                TempData["ToastMessage"] = "Vui lòng chọn ngày sinh.";
                TempData["ToastType"] = "error";
                return View(registerRequest);
            }

            if (registerRequest.Password != registerRequest.ConfirmPassword)
            {
                TempData["ToastMessage"] = "Mật khẩu xác nhận không khớp.";
                TempData["ToastType"] = "error";
                return View(registerRequest);
            }

            var usernameExists = await _context.Users.AnyAsync(u => u.Username == registerRequest.Username);
            if (usernameExists)
            {
                TempData["ToastMessage"] = "Tên đăng nhập đã tồn tại.";
                TempData["ToastType"] = "error";
                return View(registerRequest);
            }

            var emailExists = await _context.Users.AnyAsync(u => u.Email == registerRequest.Email);
            if (emailExists)
            {
                TempData["ToastMessage"] = "Email đã tồn tại.";
                TempData["ToastType"] = "error";
                return View(registerRequest);
            }

            var now = DateTime.Now;
            try
            {
                using var transaction = await _context.Database.BeginTransactionAsync();
                var user = new Users
                {
                    FullName = registerRequest.FullName,
                    Username = registerRequest.Username,
                    Email = registerRequest.Email,
                    Password = Function.MD5Password(registerRequest.Password),
                    Phone = registerRequest.Phone ?? "",
                    BirthOfDate = registerRequest.BirthOfDate,
                    Address = registerRequest.Address,
                    Role = "Student",
                    IsActive = true,
                    CreatedAt = now,
                    UpdatedAt = now
                };

                _context.Users.Add(user);
                await _context.SaveChangesAsync();

                var student = new Students
                {
                    UserId = user.Id,
                    Level = "Beginner",
                    Status = "Active",
                    CreatedAt = now,
                    UpdatedAt = now
                };

                _context.Students.Add(student);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
            }
            catch
            {
                TempData["ToastMessage"] = "Đăng ký thất bại. Vui lòng thử lại.";
                TempData["ToastType"] = "error";
                return View(registerRequest);
            }

            TempData["ToastMessage"] = "Đăng ký tài khoản thành công. Vui lòng đăng nhập.";
            TempData["ToastType"] = "success";
            return RedirectToAction("Login");
        }

        [HttpGet]
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            TempData["ToastMessage"] = "Đã đăng xuất.";
            TempData["ToastType"] = "success";

            return RedirectToAction("Login", "Account", new { area = "" });
        }
    }
}
