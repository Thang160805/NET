using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Admin.Models;
using TTTA.Models;

namespace TTTA.Areas.Admin.Controllers
{
    [Area("Admin")]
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
            return View();
        }
        [HttpPost]
        [AutoValidateAntiforgeryToken]
        public async Task<IActionResult> Index(LoginReq loginReq)
        {
            var user = await _context.Users.Where(u => u.Username == loginReq.Username &&
                u.Password == loginReq.Password
                && u.Role == "Admin"
                && u.IsActive == true).FirstOrDefaultAsync();
            if (user == null)
            {
                TempData["ToastMessage"] = "Sai tài khoản hoặc mật khẩu.";
                TempData["ToastType"] = "error";
                return View();
            }
            HttpContext.Session.SetString("AdminId", user.Id.ToString());
            HttpContext.Session.SetString("AdminUsername", user.Username ?? "");
            HttpContext.Session.SetString("AdminFullName", user.FullName ?? "");
            HttpContext.Session.SetString("AdminRole", user.Role ?? "");
            TempData["ToastMessage"] = "Đăng nhập thành công.";
            TempData["ToastType"] = "success";
            return RedirectToAction("Index", "Home");
        }

        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            TempData.Clear();
            return RedirectToAction("Index", "Login");
        }
    }

}
