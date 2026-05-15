using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Admin.Models.Website;
using TTTA.Models;

namespace TTTA.Areas.Admin.Controllers
{
    [Area("Admin")]
    public class WebsiteController : Controller
    {
        private readonly DataContext _context;
        private readonly IWebHostEnvironment _webHostEnvironment;

        public WebsiteController(DataContext context, IWebHostEnvironment webHostEnvironment)
        {
            _context = context;
            _webHostEnvironment = webHostEnvironment;
        }

        public async Task<IActionResult> Index()
        {
            if (!IsAdmin())
            {
                return RedirectToAction("Index", "Login");
            }

            var posts = await _context.Posts
                .AsNoTracking()
                .OrderByDescending(post => post.UpdatedAt)
                .ToListAsync();

            var items = posts.Select(post => new WebsitePostResponse
                {
                    Id = post.Id,
                    Title = post.Title,
                    Content = post.Content,
                    ImageUrl = post.ImageUrl,
                    Category = post.Category,
                    Status = post.Status,
                    CreatedAt = post.CreatedAt,
                    UpdatedAt = post.UpdatedAt
                })
                .ToList();

            var model = new WebsiteIndexViewModel
            {
                Items = items,
                TotalItems = items.Count,
                PublishedCount = items.Count(post => post.Status == "Published"),
                DraftCount = items.Count(post => post.Status == "Draft")
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreatePost(WebsitePostRequest request, string submitAction)
        {
            if (!IsAdmin())
            {
                return RedirectToAction("Index", "Login");
            }

            if (!ModelState.IsValid)
            {
                TempData["ToastMessage"] = "Vui lòng nhập đủ tiêu đề và nội dung bài viết.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index));
            }

            var imageUrl = await ResolvePostImageUrlAsync(request);
            if (imageUrl == ImageUploadInvalidMarker)
            {
                TempData["ToastMessage"] = "Ảnh đại diện chỉ hỗ trợ JPG, JPEG, PNG hoặc WEBP.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index));
            }

            var now = DateTime.Now;
            var post = new Posts
            {
                Title = request.Title.Trim(),
                Content = request.Content.Trim(),
                ImageUrl = imageUrl,
                Category = string.IsNullOrWhiteSpace(request.Category) ? null : request.Category.Trim(),
                Status = NormalizeStatus(submitAction, request.Status),
                CreatedBy = GetCurrentAdminId(),
                CreatedAt = now,
                UpdatedAt = now
            };

            _context.Posts.Add(post);
            await _context.SaveChangesAsync();

            TempData["ToastMessage"] = post.Status == "Published"
                ? "Đã xuất bản bài viết lên trang chủ."
                : "Đã lưu bản nháp bài viết.";
            TempData["ToastType"] = "success";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeletePost(long id)
        {
            if (!IsAdmin())
            {
                return RedirectToAction("Index", "Login");
            }

            var post = await _context.Posts.FirstOrDefaultAsync(item => item.Id == id);
            if (post == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy bài viết cần xóa.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index));
            }

            _context.Posts.Remove(post);
            await _context.SaveChangesAsync();

            TempData["ToastMessage"] = "Đã xóa bài viết.";
            TempData["ToastType"] = "success";

            return RedirectToAction(nameof(Index));
        }

        private bool IsAdmin()
        {
            return HttpContext.Session.GetString("AdminRole") == "Admin";
        }

        private long? GetCurrentAdminId()
        {
            return long.TryParse(HttpContext.Session.GetString("AdminId"), out var adminId)
                ? adminId
                : null;
        }

        private const string ImageUploadInvalidMarker = "__INVALID_IMAGE__";

        private async Task<string?> ResolvePostImageUrlAsync(WebsitePostRequest request)
        {
            if (request.ImageFile == null || request.ImageFile.Length == 0)
            {
                return string.IsNullOrWhiteSpace(request.ImageUrl) ? null : request.ImageUrl.Trim();
            }

            var extension = Path.GetExtension(request.ImageFile.FileName).ToLowerInvariant();
            var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp" };
            if (!allowedExtensions.Contains(extension))
            {
                return ImageUploadInvalidMarker;
            }

            var webRootPath = _webHostEnvironment.WebRootPath;
            if (string.IsNullOrWhiteSpace(webRootPath))
            {
                webRootPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            }

            var uploadFolder = Path.Combine(webRootPath, "Images", "Admin");
            Directory.CreateDirectory(uploadFolder);

            var fileName = $"post_{DateTime.Now:yyyyMMddHHmmss}_{Guid.NewGuid():N}{extension}";
            var filePath = Path.Combine(uploadFolder, fileName);

            await using var stream = new FileStream(filePath, FileMode.Create);
            await request.ImageFile.CopyToAsync(stream);

            return $"/Images/Admin/{fileName}";
        }

        private static string NormalizeStatus(string submitAction, string selectedStatus)
        {
            if (submitAction == "Published")
            {
                return "Published";
            }

            if (submitAction == "Draft")
            {
                return "Draft";
            }

            return selectedStatus == "Published" ? "Published" : "Draft";
        }
    }
}
