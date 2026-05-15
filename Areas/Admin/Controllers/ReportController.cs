using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TTTA.Models;

namespace TTTA.Areas.Admin.Controllers
{
    [Area("Admin")]
    public class ReportController : Controller
    {
        private readonly DataContext _context;
        private readonly IWebHostEnvironment _environment;

        public ReportController(DataContext dataContext, IWebHostEnvironment environment)
        {
            _context = dataContext;
            _environment = environment;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            string? search,
            string? readStatus,
            string? evaluationType,
            long? teacherId,
            long? classId,
            DateTime? fromDate,
            DateTime? toDate,
            int page = 1,
            int pageSize = 8)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            if (page < 1) page = 1;
            if (pageSize <= 0) pageSize = 8;

            search = NormalizeText(search);
            readStatus = NormalizeText(readStatus);
            evaluationType = NormalizeEvaluationType(evaluationType);

            var query = BuildReportQuery();

            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(x =>
                    x.TeacherName.Contains(search) ||
                    x.TeacherEmail.Contains(search) ||
                    x.ClassName.Contains(search) ||
                    x.CourseCode.Contains(search) ||
                    x.CourseName.Contains(search) ||
                    x.RoomName.Contains(search) ||
                    x.TaughtContent.Contains(search) ||
                    x.ClassEvaluation.Contains(search) ||
                    x.NextPlan.Contains(search));
            }

            if (readStatus == "read")
            {
                query = query.Where(x => x.IsRead);
            }
            else if (readStatus == "unread")
            {
                query = query.Where(x => !x.IsRead);
            }

            if (!string.IsNullOrWhiteSpace(evaluationType))
            {
                query = query.Where(x => x.EvaluationType == evaluationType);
            }

            if (teacherId.HasValue)
            {
                query = query.Where(x => x.TeacherId == teacherId.Value);
            }

            if (classId.HasValue)
            {
                query = query.Where(x => x.ClassId == classId.Value);
            }

            if (fromDate.HasValue)
            {
                var start = fromDate.Value.Date;
                query = query.Where(x => x.SubmittedAt >= start);
            }

            if (toDate.HasValue)
            {
                var end = toDate.Value.Date.AddDays(1);
                query = query.Where(x => x.SubmittedAt < end);
            }

            var totalItems = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);
            if (totalPages > 0 && page > totalPages)
            {
                page = totalPages;
            }

            var rows = await query
                .OrderByDescending(x => x.SubmittedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var items = rows
                .Select(BuildReportListItem)
                .ToList();

            var model = new ReportIndexViewModel
            {
                Items = items,
                Summary = await BuildSummaryAsync(),
                TeacherOptions = await BuildTeacherOptionsAsync(),
                ClassOptions = await BuildClassOptionsAsync(),
                Search = search,
                ReadStatus = readStatus,
                EvaluationType = evaluationType,
                TeacherId = teacherId,
                ClassId = classId,
                FromDate = fromDate,
                ToDate = toDate,
                CurrentPage = page,
                PageSize = pageSize,
                TotalItems = totalItems,
                TotalPages = totalPages
            };

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Details(long id)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            var report = await _context.TeacherReports
                .AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new
                {
                    x.Id,
                    x.IsRead
                })
                .FirstOrDefaultAsync();

            if (report == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy báo cáo giáo viên.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index));
            }

            if (!report.IsRead)
            {
                await _context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE TeacherReports SET IsRead = 1, ReadAt = {DateTime.Now} WHERE Id = {id}");
            }

            var row = await BuildReportQuery()
                .FirstOrDefaultAsync(x => x.Id == id);

            if (row == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy báo cáo giáo viên.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index));
            }

            return View(new ReportDetailViewModel
            {
                Report = BuildReportDetail(row)
            });
        }

        [HttpGet]
        public async Task<IActionResult> OpenFile(long id, string fileName)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            fileName = Path.GetFileName(fileName ?? "");
            if (id <= 0 || string.IsNullOrWhiteSpace(fileName))
            {
                return NotFound();
            }

            var report = await _context.TeacherReports
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id);

            if (report == null)
            {
                return NotFound();
            }

            var attachment = ParseAttachments(report.AttachmentsJson)
                .FirstOrDefault(x => string.Equals(x.StoredFileName, fileName, StringComparison.OrdinalIgnoreCase));

            if (attachment == null || string.IsNullOrWhiteSpace(attachment.RelativeUrl))
            {
                return NotFound();
            }

            var webRootPath = string.IsNullOrWhiteSpace(_environment.WebRootPath)
                ? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot")
                : _environment.WebRootPath;

            var relativePath = attachment.RelativeUrl
                .TrimStart('/', '\\')
                .Replace('/', Path.DirectorySeparatorChar)
                .Replace('\\', Path.DirectorySeparatorChar);

            var filePath = Path.GetFullPath(Path.Combine(webRootPath, relativePath));
            var allowedRoot = Path.GetFullPath(Path.Combine(webRootPath, "File"));
            var isAllowedFile = filePath.StartsWith(allowedRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                || string.Equals(filePath, allowedRoot, StringComparison.OrdinalIgnoreCase);

            if (!isAllowedFile || !System.IO.File.Exists(filePath))
            {
                return NotFound();
            }

            var contentType = string.IsNullOrWhiteSpace(attachment.ContentType)
                ? "application/octet-stream"
                : attachment.ContentType;

            var displayFileName = string.IsNullOrWhiteSpace(attachment.OriginalFileName)
                ? attachment.StoredFileName
                : attachment.OriginalFileName;

            Response.Headers["Content-Disposition"] = "inline; filename*=UTF-8''" + Uri.EscapeDataString(displayFileName);
            return new PhysicalFileResult(filePath, contentType)
            {
                EnableRangeProcessing = true
            };
        }

        private IQueryable<ReportQueryRow> BuildReportQuery()
        {
            var query =
                from report in _context.TeacherReports.AsNoTracking()
                join teacher in _context.Teachers.AsNoTracking() on report.TeacherId equals teacher.Id into teacherRows
                from teacher in teacherRows.DefaultIfEmpty()
                join user in _context.Users.AsNoTracking() on teacher.UserId equals user.Id into userRows
                from user in userRows.DefaultIfEmpty()
                join currentClass in _context.Classes.AsNoTracking() on report.ClassId equals currentClass.Id into classRows
                from currentClass in classRows.DefaultIfEmpty()
                join course in _context.Courses.AsNoTracking() on currentClass.CourseId equals course.Id into courseRows
                from course in courseRows.DefaultIfEmpty()
                join room in _context.Rooms.AsNoTracking() on currentClass.RoomId equals room.Id into roomRows
                from room in roomRows.DefaultIfEmpty()
                select new ReportQueryRow
                {
                    Id = report.Id,
                    TeacherId = report.TeacherId,
                    ClassId = report.ClassId,
                    TeacherName = user == null || user.FullName == "" ? "Chưa cập nhật giáo viên" : user.FullName,
                    TeacherEmail = user == null ? "" : user.Email,
                    TeacherAvatar = user == null ? "" : user.Avatar,
                    ClassName = currentClass == null ? "Chưa cập nhật lớp học" : currentClass.ClassName,
                    CourseCode = course == null ? "" : course.CourseCode,
                    CourseName = course == null ? "Chưa cập nhật khóa học" : course.CourseName,
                    RoomName = room == null ? "Chưa cập nhật phòng" : room.RoomName,
                    EvaluationType = report.EvaluationType,
                    TaughtContent = report.TaughtContent,
                    ClassEvaluation = report.ClassEvaluation,
                    NextPlan = report.NextPlan,
                    AttachmentsJson = report.AttachmentsJson,
                    IsRead = report.IsRead,
                    SubmittedAt = report.SubmittedAt
                };

            return query;
        }

        private async Task<ReportSummaryResponse> BuildSummaryAsync()
        {
            var todayStart = DateTime.Today;
            var tomorrowStart = todayStart.AddDays(1);

            var rows = await _context.TeacherReports
                .AsNoTracking()
                .Select(x => new
                {
                    x.IsRead,
                    x.SubmittedAt,
                    x.AttachmentsJson
                })
                .ToListAsync();

            return new ReportSummaryResponse
            {
                TotalReports = rows.Count,
                UnreadReports = rows.Count(x => !x.IsRead),
                ReadReports = rows.Count(x => x.IsRead),
                TodayReports = rows.Count(x => x.SubmittedAt >= todayStart && x.SubmittedAt < tomorrowStart),
                AttachmentCount = rows.Sum(x => ParseAttachments(x.AttachmentsJson).Count)
            };
        }

        private async Task<List<ReportOptionResponse>> BuildTeacherOptionsAsync()
        {
            var rows = await BuildReportQuery()
                .Select(x => new
                {
                    x.TeacherId,
                    x.TeacherName
                })
                .ToListAsync();

            return rows
                .GroupBy(x => x.TeacherId)
                .Select(g => new ReportOptionResponse
                {
                    Id = g.Key,
                    Name = g.Select(x => x.TeacherName).FirstOrDefault() ?? "Chưa cập nhật giáo viên"
                })
                .OrderBy(x => x.Name)
                .ToList();
        }

        private async Task<List<ReportOptionResponse>> BuildClassOptionsAsync()
        {
            var rows = await BuildReportQuery()
                .Select(x => new
                {
                    x.ClassId,
                    x.ClassName,
                    x.CourseCode
                })
                .ToListAsync();

            return rows
                .GroupBy(x => x.ClassId)
                .Select(g => new ReportOptionResponse
                {
                    Id = g.Key,
                    Name = g.Select(x => string.IsNullOrWhiteSpace(x.CourseCode)
                        ? x.ClassName
                        : x.ClassName + " (" + x.CourseCode + ")").FirstOrDefault() ?? "Chưa cập nhật lớp học"
                })
                .OrderBy(x => x.Name)
                .ToList();
        }

        private static ReportListItemResponse BuildReportListItem(ReportQueryRow row)
        {
            var attachments = ParseAttachments(row.AttachmentsJson);
            return new ReportListItemResponse
            {
                Id = row.Id,
                TeacherId = row.TeacherId,
                TeacherName = row.TeacherName,
                TeacherEmail = row.TeacherEmail,
                TeacherAvatar = row.TeacherAvatar,
                ClassId = row.ClassId,
                ClassName = row.ClassName,
                CourseCode = row.CourseCode,
                CourseName = row.CourseName,
                RoomName = row.RoomName,
                EvaluationType = row.EvaluationType,
                EvaluationTypeText = BuildEvaluationTypeText(row.EvaluationType),
                TaughtContent = row.TaughtContent,
                ClassEvaluation = row.ClassEvaluation,
                NextPlan = row.NextPlan,
                AttachmentCount = attachments.Count,
                Attachments = attachments,
                IsRead = row.IsRead,
                SubmittedAt = row.SubmittedAt
            };
        }

        private static ReportDetailResponse BuildReportDetail(ReportQueryRow row)
        {
            var item = BuildReportListItem(row);
            return new ReportDetailResponse
            {
                Id = item.Id,
                TeacherId = item.TeacherId,
                TeacherName = item.TeacherName,
                TeacherEmail = item.TeacherEmail,
                TeacherAvatar = item.TeacherAvatar,
                ClassId = item.ClassId,
                ClassName = item.ClassName,
                CourseCode = item.CourseCode,
                CourseName = item.CourseName,
                RoomName = item.RoomName,
                EvaluationType = item.EvaluationType,
                EvaluationTypeText = item.EvaluationTypeText,
                TaughtContent = item.TaughtContent,
                ClassEvaluation = item.ClassEvaluation,
                NextPlan = item.NextPlan,
                AttachmentCount = item.AttachmentCount,
                Attachments = item.Attachments,
                IsRead = row.IsRead,
                SubmittedAt = row.SubmittedAt
            };
        }

        private static List<ReportAttachmentResponse> ParseAttachments(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return new List<ReportAttachmentResponse>();
            }

            try
            {
                return JsonSerializer.Deserialize<List<ReportAttachmentResponse>>(
                    json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<ReportAttachmentResponse>();
            }
            catch
            {
                return new List<ReportAttachmentResponse>();
            }
        }

        private static string? NormalizeText(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private static string? NormalizeEvaluationType(string? value)
        {
            value = NormalizeText(value);
            return value == "DinhKy" || value == "CuoiBuoi" ? value : null;
        }

        private static string BuildEvaluationTypeText(string value)
        {
            return value switch
            {
                "CuoiBuoi" => "Cuối buổi",
                "DinhKy" => "Định kỳ",
                _ => "Chưa cập nhật"
            };
        }
    }

    public class ReportIndexViewModel
    {
        public List<ReportListItemResponse> Items { get; set; } = new List<ReportListItemResponse>();
        public ReportSummaryResponse Summary { get; set; } = new ReportSummaryResponse();
        public List<ReportOptionResponse> TeacherOptions { get; set; } = new List<ReportOptionResponse>();
        public List<ReportOptionResponse> ClassOptions { get; set; } = new List<ReportOptionResponse>();
        public string? Search { get; set; }
        public string? ReadStatus { get; set; }
        public string? EvaluationType { get; set; }
        public long? TeacherId { get; set; }
        public long? ClassId { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public int CurrentPage { get; set; }
        public int PageSize { get; set; }
        public int TotalItems { get; set; }
        public int TotalPages { get; set; }
    }

    public class ReportDetailViewModel
    {
        public ReportDetailResponse Report { get; set; } = new ReportDetailResponse();
    }

    public class ReportSummaryResponse
    {
        public int TotalReports { get; set; }
        public int UnreadReports { get; set; }
        public int ReadReports { get; set; }
        public int TodayReports { get; set; }
        public int AttachmentCount { get; set; }
    }

    public class ReportOptionResponse
    {
        public long Id { get; set; }
        public string Name { get; set; } = "";
    }

    public class ReportListItemResponse
    {
        public long Id { get; set; }
        public long TeacherId { get; set; }
        public string TeacherName { get; set; } = "";
        public string TeacherEmail { get; set; } = "";
        public string TeacherAvatar { get; set; } = "";
        public long ClassId { get; set; }
        public string ClassName { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string RoomName { get; set; } = "";
        public string EvaluationType { get; set; } = "";
        public string EvaluationTypeText { get; set; } = "";
        public string TaughtContent { get; set; } = "";
        public string ClassEvaluation { get; set; } = "";
        public string NextPlan { get; set; } = "";
        public int AttachmentCount { get; set; }
        public List<ReportAttachmentResponse> Attachments { get; set; } = new List<ReportAttachmentResponse>();
        public bool IsRead { get; set; }
        public DateTime SubmittedAt { get; set; }
    }

    public class ReportDetailResponse : ReportListItemResponse
    {
    }

    public class ReportAttachmentResponse
    {
        public string OriginalFileName { get; set; } = "";
        public string StoredFileName { get; set; } = "";
        public string RelativeUrl { get; set; } = "";
        public string ContentType { get; set; } = "";
        public long Size { get; set; }
    }

    public class ReportQueryRow
    {
        public long Id { get; set; }
        public long TeacherId { get; set; }
        public string TeacherName { get; set; } = "";
        public string TeacherEmail { get; set; } = "";
        public string TeacherAvatar { get; set; } = "";
        public long ClassId { get; set; }
        public string ClassName { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string RoomName { get; set; } = "";
        public string EvaluationType { get; set; } = "";
        public string TaughtContent { get; set; } = "";
        public string ClassEvaluation { get; set; } = "";
        public string NextPlan { get; set; } = "";
        public string AttachmentsJson { get; set; } = "";
        public bool IsRead { get; set; }
        public DateTime SubmittedAt { get; set; }
    }
}
