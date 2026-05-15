namespace TTTA.Areas.Admin.Models.Website
{
    public class WebsiteIndexViewModel
    {
        public List<WebsitePostResponse> Items { get; set; } = new();

        public WebsitePostRequest Request { get; set; } = new();

        public int PublishedCount { get; set; }

        public int DraftCount { get; set; }

        public int TotalItems { get; set; }
    }
}
