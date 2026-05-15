using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Teacher.Models;
using TTTA.Models;
using TTTA.Utilities;

namespace TTTA.Areas.Teacher.Controllers
{
    [Area("Teacher")]
    public class LoginController : Controller
    {
        private readonly DataContext _context;

        public LoginController(DataContext dataContext)
        {
            _context = dataContext;
        }

        [HttpGet]
        public IActionResult Index()
        {
            var role = HttpContext.Session.GetString("TeacherRole");
            if (role == "Teacher")
            {
                return RedirectToAction("Index", "Home");
            }

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(LoginRequest loginRequest)
        {
            if (string.IsNullOrWhiteSpace(loginRequest.Username) || string.IsNullOrWhiteSpace(loginRequest.Password))
            {
                TempData["ToastMessage"] = "Vui lòng nhập tên đăng nhập và mật khẩu.";
                TempData["ToastType"] = "error";
                return View(loginRequest);
            }

            string password = Function.MD5Password(loginRequest.Password);
            var user = await _context.Users.Include(u => u.Teacher).FirstOrDefaultAsync(u =>
                u.Username == loginRequest.Username &&
                u.Password == password &&
                u.Role == "Teacher");

            if (user == null)
            {
                TempData["ToastMessage"] = "Sai tài khoản hoặc mật khẩu.";
                TempData["ToastType"] = "error";
                return View(loginRequest);
            }

            HttpContext.Session.SetString("TeacherId", user.Id.ToString());
            HttpContext.Session.SetString("TeacherUsername", user.Username ?? "");
            HttpContext.Session.SetString("TeacherFullName", user.FullName ?? "");
            HttpContext.Session.SetString("TeacherRole", user.Role ?? "");
            HttpContext.Session.SetString("TeacherAvatar", user.Avatar ?? "");

            TempData["ToastMessage"] = "Đăng nhập thành công.";
            TempData["ToastType"] = "success";
            return RedirectToAction("Index", "Home");
        }

        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            TempData["ToastMessage"] = "Đã đăng xuất.";
            TempData["ToastType"] = "success";
            return RedirectToAction("Index", "Login");
        }
    }
}
