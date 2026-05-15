using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Student.Models.Notification;
using TTTA.Models;

namespace TTTA.Areas.Student.Controllers
{
    [Area("Student")]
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
            var userId = GetCurrentStudentUserId();
            if (!userId.HasValue)
            {
                return RedirectToAction("Login", "Account", new { area = "" });
            }

            status = NormalizeText(status);
            type = NormalizeText(type);

            var classIds = await GetStudentClassIdsAsync(userId.Value);
            var items = await LoadNotificationsAsync(userId.Value, "Student", "Guest", true, classIds);
            items = ApplyFilters(items, status, type);

            return View(new NotificationIndexViewModel
            {
                Items = items,
                Summary = BuildSummary(items),
                Status = status,
                Type = type
            });
        }

        [HttpGet]
        public async Task<IActionResult> Summary()
        {
            var userId = GetCurrentStudentUserId();
            if (!userId.HasValue)
            {
                return Unauthorized();
            }

            var classIds = await GetStudentClassIdsAsync(userId.Value);
            var items = await LoadNotificationsAsync(userId.Value, "Student", "Guest", true, classIds);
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
            var userId = GetCurrentStudentUserId();
            if (!userId.HasValue)
            {
                return RedirectToAction("Login", "Account", new { area = "" });
            }

            var classIds = await GetStudentClassIdsAsync(userId.Value);
            var items = await LoadNotificationsAsync(userId.Value, "Student", "Guest", true, classIds);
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
            var userId = GetCurrentStudentUserId();
            if (!userId.HasValue)
            {
                return RedirectToAction("Login", "Account", new { area = "" });
            }

            var classIds = await GetStudentClassIdsAsync(userId.Value);
            var items = await LoadNotificationsAsync(userId.Value, "Student", "Guest", true, classIds);
            foreach (var item in items.Where(x => !x.IsRead))
            {
                await MarkNotificationAsReadAsync(item.Id, userId.Value);
            }

            TempData["ToastMessage"] = "Đã đánh dấu tất cả thông báo là đã đọc.";
            TempData["ToastType"] = "success";
            return RedirectToAction(nameof(Index));
        }

        private long? GetCurrentStudentUserId()
        {
            var role = HttpContext.Session.GetString("StudentRole");
            var userIdText = HttpContext.Session.GetString("StudentId");
            if (role != "Student" || !long.TryParse(userIdText, out var userId))
            {
                return null;
            }

            return userId;
        }

        private async Task<List<long>> GetStudentClassIdsAsync(long userId)
        {
            var studentId = await _context.Students
                .AsNoTracking()
                .Where(x => x.UserId == userId)
                .Select(x => (long?)x.Id)
                .FirstOrDefaultAsync();

            if (!studentId.HasValue)
            {
                return new List<long>();
            }

            return await _context.Enrollments
                .AsNoTracking()
                .Where(x =>
                    x.StudentId == studentId.Value &&
                    x.Status != "Inactive" &&
                    x.Status != "Cancelled")
                .Select(x => x.ClassId)
                .ToListAsync();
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
                    item.OpenUrl = Url.Action(nameof(Open), "Notification", new { area = "Student", id = item.Id }) ?? "#";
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
