namespace TTTA.Areas.Admin.Models.Profile
{
    public class AdminChangePasswordResponse
    {
        public long AdminId { get; set; }
        public string AdminCode { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Username { get; set; } = "";
        public string Email { get; set; } = "";
        public string StatusText { get; set; } = "";
    }
}
