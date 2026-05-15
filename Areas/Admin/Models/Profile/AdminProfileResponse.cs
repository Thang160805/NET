namespace TTTA.Areas.Admin.Models.Profile
{
    public class AdminProfileResponse
    {
        public long AdminId { get; set; }
        public string AdminCode { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Initials { get; set; } = "";
        public string Username { get; set; } = "";
        public string Email { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Address { get; set; } = "";
        public string RoleText { get; set; } = "";
        public string DepartmentText { get; set; } = "";
        public string StatusText { get; set; } = "";
        public string StatusClass { get; set; } = "";
        public string CreatedAtText { get; set; } = "";
        public string UpdatedAtText { get; set; } = "";
    }
}
