using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using TTTA.Models;

namespace TTTA.Controllers;

public class HomeController : Controller
{
    private readonly DataContext _context;

    public HomeController(DataContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        var posts = await _context.Posts
            .AsNoTracking()
            .Where(post => post.Status == "Published")
            .OrderByDescending(post => post.CreatedAt)
            .Take(3)
            .ToListAsync();

        var model = new HomeIndexViewModel
        {
            Posts = posts.Select(post => new HomePostPreview
            {
                Id = post.Id,
                Title = post.Title,
                Excerpt = BuildExcerpt(post.Content),
                ImageUrl = post.ImageUrl,
                Category = post.Category,
                CreatedAt = post.CreatedAt
            }).ToList()
        };

        return View(model);
    }

    public IActionResult Teachers()
    {
        return View();
    }

    public async Task<IActionResult> Post(long id)
    {
        var post = await _context.Posts
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id && item.Status == "Published");

        if (post == null)
        {
            return RedirectToAction(nameof(Index));
        }

        return View(post);
    }

    private static string BuildExcerpt(string content)
    {
        var compact = string.Join(" ", (content ?? "").Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries));
        return compact.Length <= 150 ? compact : compact[..150] + "...";
    }



    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
