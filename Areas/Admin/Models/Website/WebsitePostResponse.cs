namespace TTTA.Areas.Admin.Models.Website
{
    public class WebsitePostResponse
    {
        public long Id { get; set; }

        public string Title { get; set; } = "";

        public string Content { get; set; } = "";

        public string? ImageUrl { get; set; }

        public string? Category { get; set; }

        public string Status { get; set; } = "Draft";

        public DateTime CreatedAt { get; set; }

        public DateTime UpdatedAt { get; set; }
    }
}
