namespace TTTA.Areas.Admin.Models.Class
{
    public class CreateClassRoomResponse
    {
        public long RoomId { get; set; }
        public string RoomName { get; set; } = "";
        public string RoomCode { get; set; } = "";
        public int Capacity { get; set; }
        public string Location { get; set; } = "";
        public bool Status { get; set; }
    }
}
