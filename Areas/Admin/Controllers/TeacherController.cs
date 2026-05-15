using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Admin.Models;
using TTTA.Models;
using TTTA.Utilities;

namespace TTTA.Areas.Admin.Controllers
{
    [Area("Admin")]
    public class TeacherController : Controller
    {
        private readonly DataContext _context;

        public TeacherController(DataContext dataContext)
        {
            _context = dataContext;
        }
        public async Task<IActionResult> Index(string? search, string? subject, int page = 1, int pageSize = 6)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }
            if (page < 1) page = 1;
            if (pageSize <= 0) pageSize = 6;

            var query = _context.Teachers
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();
                query = query.Where(t =>
                    t.User.FullName.Contains(search) ||
                    (t.User.Phone != null && t.User.Phone.Contains(search)) ||
                    t.User!.Email.Contains(search));
            }

            if (!string.IsNullOrWhiteSpace(subject))
            {
                subject = subject.Trim();
                query = query.Where(t =>
                    t.Specialization != null && t.Specialization.Contains(subject));
            }

            var totalItems = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);

            if (totalPages > 0 && page > totalPages)
                page = totalPages;

            var list = await query
                .OrderBy(t => t.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(t => new TeacherReponse
                {
                    UserId = t.UserId,
                    Avatar = t.User!.Avatar,
                    FullName = t.User!.FullName,
                    Phone = t.User!.Phone,
                    Email = t.User!.Email,
                    Specialization = t.Specialization,
                    Status = t.Status
                })
                .ToListAsync();

            var model = new TeacherIndexViewModel
            {
                Items = list,
                Search = search,
                Subject = subject,
                CurrentPage = page,
                PageSize = pageSize,
                TotalItems = totalItems,
                TotalPages = totalPages
            };

            return View(model);
        }

        [HttpGet]
        public IActionResult Create()
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }
            return View();
        }

        [HttpPost]
        [AutoValidateAntiforgeryToken]
        public async Task<IActionResult> Create(TeacherRequest teacherRequest)
        {
            bool EmailExist = await _context.Users.Where(u => u.Email == teacherRequest.Email).AnyAsync();
            if (EmailExist)
            {
                TempData["ToastMessage"] = "Email đã tồn tại";
                TempData["ToastType"] = "error";
                return View(teacherRequest);
            }
            bool UsernameExist = await _context.Users.Where(u => u.Username == teacherRequest.Username).AnyAsync();
            if (UsernameExist)
            {
                TempData["ToastMessage"] = "Tên đăng nhập đã tồn tại";
                TempData["ToastType"] = "error";
                return View(teacherRequest);
            }
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var user = new Users();
                user.FullName = teacherRequest.FullName;
                user.Username = teacherRequest.Username;
                user.Email = teacherRequest.Email;
                user.Password = Function.MD5Password(teacherRequest.Password);
                user.BirthOfDate = teacherRequest.BirthOfDate;
                user.Phone = teacherRequest.Phone;
                user.Address = teacherRequest.Address;
                user.Role = "Teacher";
                user.IsActive = true;
                user.Avatar = "/Images/default_AVA.jpg";
                user.CreatedAt = DateTime.Now;
                user.UpdatedAt = DateTime.Now;
                _context.Users.Add(user);
                await _context.SaveChangesAsync();
                var teacher = new Teachers();
                teacher.UserId = user.Id;
                teacher.Specialization = teacherRequest.Specialization;
                teacher.JoinDate = teacherRequest.JoinDate;
                teacher.Status = "Active";
                teacher.CreatedAt = DateTime.Now;
                teacher.UpdatedAt = DateTime.Now;
                _context.Teachers.Add(teacher);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                TempData["ToastMessage"] = "Tạo giáo viên thành công.";
                TempData["ToastType"] = "success";
                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "Có lỗi xảy ra khi tạo giáo viên: " + ex.Message);
                return View(teacherRequest);
            }

        }
        [HttpGet]
        public async Task<IActionResult> Edit(long? id)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }
            if (id == null || id == 0)
            {
                return NotFound();
            }

            var teacher = await _context.Teachers
                .AsNoTracking()
                .Where(t => t.UserId == id)
                .Select(t => new TeacherRequest
                {
                    FullName = t.User.FullName,
                    Email = t.User.Email,
                    BirthOfDate = t.User.BirthOfDate,
                    Phone = t.User.Phone,
                    Address = t.User.Address,
                    Specialization = t.Specialization,
                    JoinDate = t.JoinDate
                })
                .FirstOrDefaultAsync();

            if (teacher == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy giáo viên.";
                TempData["ToastType"] = "error";
                return RedirectToAction("Index");
            }

            ViewBag.TeacherId = id.Value;
            return View(teacher);
        }

        [HttpPost]
        [AutoValidateAntiforgeryToken]
        public async Task<IActionResult> Edit(long id, TeacherRequest teacherRequest)
        {
            var teacher = await _context.Teachers.FirstOrDefaultAsync(t => t.UserId == id);
            if (teacher == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy tài khoản giáo viên.";
                TempData["ToastType"] = "error";
                return RedirectToAction("Index");
            }

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == id && u.Role == "Teacher");
            if (user == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy tài khoản giáo viên.";
                TempData["ToastType"] = "error";
                return RedirectToAction("Index");
            }

            var emailExists = await _context.Users
                .AnyAsync(u => u.Email == teacherRequest.Email && u.Id != id);
            if (emailExists)
            {
                TempData["ToastMessage"] = "Email đã tồn tại";
                TempData["ToastType"] = "error";
                ViewBag.TeacherId = id;
                return View(teacherRequest);
            }

            user.FullName = teacherRequest.FullName;
            user.Email = teacherRequest.Email;
            user.BirthOfDate = teacherRequest.BirthOfDate;
            user.Phone = teacherRequest.Phone;
            user.Address = teacherRequest.Address;
            user.UpdatedAt = DateTime.Now;

            teacher.Specialization = teacherRequest.Specialization;
            teacher.JoinDate = teacherRequest.JoinDate;
            teacher.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();

            TempData["ToastMessage"] = "Cập nhật giáo viên thành công.";
            TempData["ToastType"] = "success";
            return RedirectToAction("Detail", new { id });
        }

        public async Task<IActionResult> Detail(long? id)
        {
            if (id == null || id == 0)
            {
                return NotFound();
            }
            var TeacherDetail = await _context.Teachers.
            Select(t => new TeacherDetailReponse
            {
                UserId = t.UserId,
                FullName = t.User.FullName,
                BirthOfDate = t.User.BirthOfDate,
                Address = t.User.Address,
                Phone = t.User.Phone,
                Email = t.User.Email,
                Specialization = t.Specialization,
                Role = t.User.Role,
                Status = t.Status
            }).
            FirstOrDefaultAsync(t => t.UserId == id);
            if (TeacherDetail == null)
            {
                return NotFound();
            }

            return View(TeacherDetail);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(long id)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == id && u.Role == "Teacher");
            if (user == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy giáo viên.";
                TempData["ToastType"] = "error";
                return RedirectToAction("Index");
            }

            try
            {
                var teacher = await _context.Teachers.FirstOrDefaultAsync(t => t.UserId == id);
                if (teacher != null)
                {
                    _context.Teachers.Remove(teacher);
                }

                _context.Users.Remove(user);
                await _context.SaveChangesAsync();

                TempData["ToastMessage"] = "Xóa giáo viên thành công.";
                TempData["ToastType"] = "success";
            }
            catch (Exception ex)
            {
                TempData["ToastMessage"] = "Xóa thất bại: " + ex.Message;
                TempData["ToastType"] = "error";
            }

            return RedirectToAction("Index");
        }

    }
}
