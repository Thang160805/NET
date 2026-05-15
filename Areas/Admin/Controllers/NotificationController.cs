using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Admin.Models.Notification;
using TTTA.Models;

namespace TTTA.Areas.Admin.Controllers
{
    [Area("Admin")]
    public class NotificationController : Controller
    {
        private readonly DataContext _context;

        public NotificationController(DataContext dataContext)
        {
            _context = dataContext;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? status, string? type)
        {
            var userId = GetCurrentAdminUserId();
            if (!userId.HasValue)
            {
                return RedirectToAction("Index", "Login");
            }

            status = NormalizeText(status);
            type = NormalizeText(type);

            var items = await LoadNotificationsAsync(userId.Value, "Admin", "", false, new List<long>());
            items = ApplyFilters(items, status, type);

            var model = new NotificationIndexViewModel
            {
                Items = items,
                Summary = BuildSummary(items),
                Status = status,
                Type = type
            };

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var userId = GetCurrentAdminUserId();
            if (!userId.HasValue)
            {
                return RedirectToAction("Index", "Login");
            }

            return View(await BuildCreateViewModelAsync(new NotificationCreateRequest()));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(NotificationCreateRequest request)
        {
            var userId = GetCurrentAdminUserId();
            if (!userId.HasValue)
            {
                return RedirectToAction("Index", "Login");
            }

            request.Title = request.Title?.Trim() ?? "";
            request.Content = request.Content?.Trim() ?? "";
            request.TargetRole = NormalizeTargetRole(request.TargetRole);
            request.Type = NormalizeNotificationType(request.Type);
            request.Url = request.Url?.Trim() ?? "";

            if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.Content))
            {
                TempData["ToastMessage"] = "Vui lòng nhập tiêu đề và nội dung thông báo.";
                TempData["ToastType"] = "error";
                return View(await BuildCreateViewModelAsync(request));
            }

            if (request.TargetClassId.HasValue && request.TargetClassId.Value <= 0)
            {
                request.TargetClassId = null;
            }

            await InsertNotificationAsync(request, userId.Value);

            TempData["ToastMessage"] = "Đã gửi thông báo.";
            TempData["ToastType"] = "success";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Summary()
        {
            var userId = GetCurrentAdminUserId();
            if (!userId.HasValue)
            {
                return Unauthorized();
            }

            var items = await LoadNotificationsAsync(userId.Value, "Admin", "", false, new List<long>());
            var summary = BuildSummary(items);

            return Json(new
            {
                unreadCount = summary.UnreadCount,
                items = items.Take(5)
            });
        }

        [HttpGet]
        public async Task<IActionResult> Open(long id)
        {
            var userId = GetCurrentAdminUserId();
            if (!userId.HasValue)
            {
                return RedirectToAction("Index", "Login");
            }

            var items = await LoadNotificationsAsync(userId.Value, "Admin", "", false, new List<long>());
            var item = items.FirstOrDefault(x => x.Id == id);
            if (item == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy thông báo.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index));
            }

            await MarkNotificationAsReadAsync(id, userId.Value);

            if (!string.IsNullOrWhiteSpace(item.Url) && Url.IsLocalUrl(item.Url))
            {
                return Redirect(item.Url);
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAllRead()
        {
            var userId = GetCurrentAdminUserId();
            if (!userId.HasValue)
            {
                return RedirectToAction("Index", "Login");
            }

            var items = await LoadNotificationsAsync(userId.Value, "Admin", "", false, new List<long>());
            foreach (var item in items.Where(x => !x.IsRead))
            {
                await MarkNotificationAsReadAsync(item.Id, userId.Value);
            }

            TempData["ToastMessage"] = "Đã đánh dấu tất cả thông báo là đã đọc.";
            TempData["ToastType"] = "success";
            return RedirectToAction(nameof(Index));
        }

        private long? GetCurrentAdminUserId()
        {
            var role = HttpContext.Session.GetString("AdminRole");
            var userIdText = HttpContext.Session.GetString("AdminId");
            if (role != "Admin" || !long.TryParse(userIdText, out var userId))
            {
                return null;
            }

            return userId;
        }

        private async Task<NotificationCreateViewModel> BuildCreateViewModelAsync(NotificationCreateRequest request)
        {
            return new NotificationCreateViewModel
            {
                Request = request,
                ClassOptions = await BuildClassOptionsAsync()
            };
        }

        private async Task<List<NotificationOptionResponse>> BuildClassOptionsAsync()
        {
            return await _context.Classes
                .AsNoTracking()
                .Join(
                    _context.Courses.AsNoTracking(),
                    currentClass => currentClass.CourseId,
                    course => course.Id,
                    (currentClass, course) => new NotificationOptionResponse
                    {
                        Id = currentClass.Id,
                        Name = currentClass.ClassName + " (" + course.CourseCode + ")"
                    })
                .OrderBy(x => x.Name)
                .ToListAsync();
        }

        private async Task InsertNotificationAsync(NotificationCreateRequest request, long createdBy)
        {
            var now = DateTime.Now;
            long? targetClassId = request.TargetClassId;

            await _context.Database.ExecuteSqlInterpolatedAsync($@"
INSERT INTO Notifications
    (Title, Content, TargetRole, TargetClassId, Type, Url, SentAt, CreatedBy, CreatedAt, UpdatedAt)
VALUES
    ({request.Title}, {request.Content}, {request.TargetRole}, {targetClassId}, {request.Type}, {request.Url}, {now}, {createdBy}, {now}, {now})");
        }

        private async Task<List<NotificationItemResponse>> LoadNotificationsAsync(
            long userId,
            string role,
            string altRole,
            bool filterByClass,
            List<long> classIds)
        {
            var items = new List<NotificationItemResponse>();
            var connection = _context.Database.GetDbConnection();
            var shouldCloseConnection = connection.State != ConnectionState.Open;

            if (shouldCloseConnection)
            {
                await connection.OpenAsync();
            }

            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = @"
SELECT
    n.Id,
    n.Title,
    n.Content,
    n.TargetRole,
    n.TargetClassId,
    n.Type,
    n.Url,
    n.CreatedAt,
    CASE WHEN nr.IsRead = 1 THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS IsRead
FROM Notifications n
LEFT JOIN NotificationReads nr ON nr.NotificationId = n.Id AND nr.UserId = @userId
WHERE
    (n.TargetRole = 'All' OR n.TargetRole = @role OR n.TargetRole = @altRole)
    AND (n.SentAt IS NULL OR n.SentAt <= SYSDATETIME())
ORDER BY n.CreatedAt DESC";

                AddParameter(command, "@userId", userId);
                AddParameter(command, "@role", role);
                AddParameter(command, "@altRole", altRole);

                await using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var targetClassId = reader.IsDBNull(4) ? (long?)null : reader.GetInt64(4);
                    if (filterByClass && targetClassId.HasValue && targetClassId.Value > 0 && !classIds.Contains(targetClassId.Value))
                    {
                        continue;
                    }

                    var item = new NotificationItemResponse
                    {
                        Id = reader.GetInt64(0),
                        Title = ReadString(reader, 1),
                        Content = ReadString(reader, 2),
                        TargetRole = ReadString(reader, 3),
                        TargetClassId = targetClassId,
                        Type = ReadString(reader, 5),
                        Url = ReadString(reader, 6),
                        CreatedAt = reader.IsDBNull(7) ? DateTime.Now : reader.GetDateTime(7),
                        IsRead = !reader.IsDBNull(8) && reader.GetBoolean(8)
                    };

                    FillDisplayFields(item);
                    item.OpenUrl = Url.Action(nameof(Open), "Notification", new { area = "Admin", id = item.Id }) ?? "#";
                    items.Add(item);
                }
            }
            finally
            {
                if (shouldCloseConnection)
                {
                    await connection.CloseAsync();
                }
            }

            return items;
        }

        private async Task MarkNotificationAsReadAsync(long notificationId, long userId)
        {
            var now = DateTime.Now;
            await _context.Database.ExecuteSqlInterpolatedAsync($@"
IF EXISTS (SELECT 1 FROM NotificationReads WHERE NotificationId = {notificationId} AND UserId = {userId})
BEGIN
    UPDATE NotificationReads
    SET IsRead = 1, ReadAt = {now}
    WHERE NotificationId = {notificationId} AND UserId = {userId}
END
ELSE
BEGIN
    INSERT INTO NotificationReads (NotificationId, UserId, IsRead, ReadAt, CreatedAt)
    VALUES ({notificationId}, {userId}, 1, {now}, {now})
END");
        }

        private static List<NotificationItemResponse> ApplyFilters(List<NotificationItemResponse> items, string? status, string? type)
        {
            var query = items.AsEnumerable();

            if (status == "Unread")
            {
                query = query.Where(x => !x.IsRead);
            }
            else if (status == "Read")
            {
                query = query.Where(x => x.IsRead);
            }

            if (!string.IsNullOrWhiteSpace(type))
            {
                query = query.Where(x => x.Type == type);
            }

            return query.ToList();
        }

        private static NotificationSummaryResponse BuildSummary(List<NotificationItemResponse> items)
        {
            return new NotificationSummaryResponse
            {
                TotalItems = items.Count,
                UnreadCount = items.Count(x => !x.IsRead),
                ReadCount = items.Count(x => x.IsRead),
                TodayCount = items.Count(x => x.CreatedAt.Date == DateTime.Today)
            };
        }

        private static void FillDisplayFields(NotificationItemResponse item)
        {
            item.Type = string.IsNullOrWhiteSpace(item.Type) ? "System" : item.Type;
            item.TypeText = item.Type switch
            {
                "Schedule" => "Lịch học",
                "Report" => "Báo cáo",
                "Finance" => "Tài chính",
                "Course" => "Khóa học",
                "Attendance" => "Điểm danh",
                _ => "Hệ thống"
            };

            item.TypeClass = item.Type switch
            {
                "Schedule" => "border-blue-100 bg-blue-50 text-blue-700",
                "Report" => "border-indigo-100 bg-indigo-50 text-indigo-700",
                "Finance" => "border-emerald-100 bg-emerald-50 text-emerald-700",
                "Course" => "border-violet-100 bg-violet-50 text-violet-700",
                "Attendance" => "border-amber-100 bg-amber-50 text-amber-700",
                _ => "border-slate-200 bg-slate-50 text-slate-600"
            };

            item.CreatedAtText = item.CreatedAt.ToString("HH:mm dd/MM/yyyy");
        }

        private static string NormalizeTargetRole(string? value)
        {
            return value switch
            {
                "All" => "All",
                "Admin" => "Admin",
                "Teacher" => "Teacher",
                "Student" => "Student",
                "Guest" => "Guest",
                "Parent" => "Parent",
                _ => "Teacher"
            };
        }

        private static string NormalizeNotificationType(string? value)
        {
            return value switch
            {
                "Schedule" => "Schedule",
                "Report" => "Report",
                "Finance" => "Finance",
                "Course" => "Course",
                "Attendance" => "Attendance",
                _ => "System"
            };
        }

        private static string? NormalizeText(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private static void AddParameter(DbCommand command, string name, object value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value;
            command.Parameters.Add(parameter);
        }

        private static string ReadString(DbDataReader reader, int index)
        {
            return reader.IsDBNull(index) ? "" : reader.GetString(index);
        }
    }
}
