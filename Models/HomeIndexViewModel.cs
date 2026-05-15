namespace TTTA.Models
{
    public class HomeIndexViewModel
    {
        public List<HomePostPreview> Posts { get; set; } = new List<HomePostPreview>();
    }

    public class HomePostPreview
    {
        public long Id { get; set; }

        public string Title { get; set; } = "";

        public string Excerpt { get; set; } = "";

        public string? ImageUrl { get; set; }

        public string? Category { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}
