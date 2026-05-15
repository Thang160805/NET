using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace TTTA.Areas.Admin.Models.Website
{
    public class WebsitePostRequest
    {
        [Required(ErrorMessage = "Vui lòng nhập tiêu đề bài viết.")]
        [StringLength(255)]
        public string Title { get; set; } = "";

        [Required(ErrorMessage = "Vui lòng nhập nội dung bài viết.")]
        public string Content { get; set; } = "";

        [StringLength(255)]
        public string? ImageUrl { get; set; }

        public IFormFile? ImageFile { get; set; }

        [StringLength(100)]
        public string? Category { get; set; }

        public string Status { get; set; } = "Draft";
    }
}
