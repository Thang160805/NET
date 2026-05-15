using System.Data;
using System.Data.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Admin.Models.Finance;
using TTTA.Models;

namespace TTTA.Areas.Admin.Controllers
{
    [Area("Admin")]
    public class FinanceController : Controller
    {
        private const decimal MinimumPaidTeachingHours = 1.75m;
        private const decimal MaximumPaidTeachingHours = 2m;

        private readonly DataContext _context;

        public FinanceController(DataContext dataContext)
        {
            _context = dataContext;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? salaryMonth, long? teacherId)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            var model = await BuildFinanceIndexViewModelAsync(salaryMonth, teacherId);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CalculateTeacherSalaries(string? salaryMonth, long? teacherId)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            var model = await BuildFinanceIndexViewModelAsync(salaryMonth, teacherId);
            var itemsToSave = model.TeacherSalaries
                .Where(t => t.TotalTeachingHours > 0)
                .ToList();

            if (itemsToSave.Count == 0)
            {
                TempData["ToastMessage"] = "Không có dữ liệu chấm công hợp lệ để tính lương.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(Index), new { salaryMonth = model.Filter.SalaryMonth, teacherId });
            }

            await SaveTeacherSalaryResultsAsync(model.Filter.SalaryMonth, itemsToSave);

            TempData["ToastMessage"] = "Đã tính và lưu bảng lương giáo viên theo dữ liệu chấm công.";
            TempData["ToastType"] = "success";
            return RedirectToAction(nameof(Index), new { salaryMonth = model.Filter.SalaryMonth, teacherId });
        }

        [HttpGet]
        public async Task<IActionResult> CreateStudentPayment()
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            var model = await BuildStudentPaymentViewModelAsync();
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateStudentPayment(FinanceStudentPaymentRequest request)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            if (request.StudentId <= 0)
            {
                TempData["ToastMessage"] = "Vui lòng chọn học viên.";
                TempData["ToastType"] = "error";
                return View(await BuildStudentPaymentViewModelAsync(request));
            }

            if (request.CourseId <= 0)
            {
                TempData["ToastMessage"] = "Vui lòng chọn khóa học.";
                TempData["ToastType"] = "error";
                return View(await BuildStudentPaymentViewModelAsync(request));
            }

            if (request.Amount <= 0)
            {
                TempData["ToastMessage"] = "Số tiền học viên nạp phải lớn hơn 0.";
                TempData["ToastType"] = "error";
                return View(await BuildStudentPaymentViewModelAsync(request));
            }

            var student = await _context.Students
                .AsNoTracking()
                .Include(t => t.User)
                .FirstOrDefaultAsync(t => t.Id == request.StudentId && t.User.Role == "Student");
            if (student == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy học viên.";
                TempData["ToastType"] = "error";
                return View(await BuildStudentPaymentViewModelAsync(request));
            }

            var course = await _context.CourseRegistrations
                .AsNoTracking()
                .Where(t => t.StudentId == request.StudentId && t.Status != "Cancelled")
                .Join(
                    _context.CourseScheduleGroups.AsNoTracking(),
                    registration => registration.CourseScheduleGroupId,
                    group => group.Id,
                    (registration, group) => new
                    {
                        registration.StudentId,
                        group.CourseId
                    })
                .Join(
                    _context.Courses.AsNoTracking(),
                    item => item.CourseId,
                    currentCourse => currentCourse.Id,
                    (item, currentCourse) => currentCourse)
                .FirstOrDefaultAsync(t => t.Id == request.CourseId);
            if (course == null)
            {
                TempData["ToastMessage"] = "Học viên chưa đăng ký khóa học này.";
                TempData["ToastType"] = "error";
                return View(await BuildStudentPaymentViewModelAsync(request));
            }

            var totalAmount = course.Price;
            request.TotalAmount = totalAmount;
            if (totalAmount <= 0)
            {
                TempData["ToastMessage"] = "Tổng học phí phải lớn hơn 0.";
                TempData["ToastType"] = "error";
                return View(await BuildStudentPaymentViewModelAsync(request));
            }

            await SaveStudentPaymentAsync(request, totalAmount, DateTime.Now);

            TempData["ToastMessage"] = "Đã ghi nhận học phí học viên nạp.";
            TempData["ToastType"] = "success";
            return RedirectToAction(nameof(CreateStudentPayment));
        }

        [HttpGet]
        public async Task<IActionResult> StudentPaymentHistory(long id)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            var model = await BuildStudentPaymentHistoryViewModelAsync(id);
            if (model == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy công nợ học phí.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(CreateStudentPayment));
            }

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> EditStudentPayment(long id)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            var request = await LoadEditStudentPaymentRequestAsync(id);
            if (request == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy lần nạp học phí.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(CreateStudentPayment));
            }

            var fee = await BuildStudentCourseFeeSummaryAsync(request.StudentCourseFeeId);
            if (fee == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy công nợ học phí.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(CreateStudentPayment));
            }

            return View(new FinanceEditStudentPaymentViewModel
            {
                Fee = fee,
                Request = request
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditStudentPayment(FinanceEditStudentPaymentRequest request)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            var currentPayment = await LoadEditStudentPaymentRequestAsync(request.Id);
            if (currentPayment == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy lần nạp học phí.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(CreateStudentPayment));
            }

            request.StudentCourseFeeId = currentPayment.StudentCourseFeeId;

            if (request.Amount <= 0)
            {
                TempData["ToastMessage"] = "Số tiền nạp phải lớn hơn 0.";
                TempData["ToastType"] = "error";
                var fee = await BuildStudentCourseFeeSummaryAsync(request.StudentCourseFeeId);
                return View(new FinanceEditStudentPaymentViewModel
                {
                    Fee = fee ?? new FinanceStudentCourseFeeResponse(),
                    Request = request
                });
            }

            if (request.PaidAt == default)
            {
                request.PaidAt = currentPayment.PaidAt == default ? DateTime.Now : currentPayment.PaidAt;
            }

            await UpdateStudentPaymentAsync(request);

            TempData["ToastMessage"] = "Đã cập nhật lần nạp học phí.";
            TempData["ToastType"] = "success";
            return RedirectToAction(nameof(StudentPaymentHistory), new { id = request.StudentCourseFeeId });
        }

        [HttpGet]
        public async Task<IActionResult> StudentTuitionReport(long? courseId, long? classId)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            var model = await BuildStudentTuitionReportViewModelAsync(courseId, classId);
            return View(model);
        }

        private async Task SaveStudentPaymentAsync(FinanceStudentPaymentRequest request, decimal totalAmount, DateTime now)
        {
            var connection = _context.Database.GetDbConnection();
            var shouldCloseConnection = connection.State != ConnectionState.Open;

            if (shouldCloseConnection)
            {
                await connection.OpenAsync();
            }

            await using var transaction = await connection.BeginTransactionAsync();
            try
            {
                long studentCourseFeeId = 0;
                decimal currentTotalAmount = totalAmount;
                decimal currentPaidAmount = 0;

                await using (var findCommand = connection.CreateCommand())
                {
                    findCommand.Transaction = transaction;
                    findCommand.CommandText = @"
SELECT TOP 1
    Id,
    TotalAmount,
    PaidAmount
FROM StudentCourseFees
WHERE StudentId = @studentId AND CourseId = @courseId
ORDER BY Id DESC";

                    AddParameter(findCommand, "@studentId", request.StudentId);
                    AddParameter(findCommand, "@courseId", request.CourseId);

                    await using var reader = await findCommand.ExecuteReaderAsync();
                    if (await reader.ReadAsync())
                    {
                        studentCourseFeeId = Convert.ToInt64(reader.GetValue(0));
                        currentTotalAmount = reader.IsDBNull(1) ? 0 : Convert.ToDecimal(reader.GetValue(1));
                        currentPaidAmount = reader.IsDBNull(2) ? 0 : Convert.ToDecimal(reader.GetValue(2));
                    }
                }

                if (studentCourseFeeId > 0)
                {
                    currentTotalAmount = totalAmount;
                    currentPaidAmount += request.Amount;

                    await using var updateCommand = connection.CreateCommand();
                    updateCommand.Transaction = transaction;
                    updateCommand.CommandText = @"
UPDATE StudentCourseFees
SET
    TotalAmount = @totalAmount,
    PaidAmount = @paidAmount,
    Status = @status,
    DueDate = CASE WHEN @hasDueDate = 1 THEN @dueDate ELSE DueDate END
WHERE Id = @id";

                    AddParameter(updateCommand, "@totalAmount", currentTotalAmount);
                    AddParameter(updateCommand, "@paidAmount", currentPaidAmount);
                    AddParameter(updateCommand, "@status", BuildStudentCourseFeeStatus(currentPaidAmount, currentTotalAmount));
                    AddParameter(updateCommand, "@hasDueDate", request.DueDate.HasValue ? 1 : 0);
                    AddParameter(updateCommand, "@dueDate", request.DueDate);
                    AddParameter(updateCommand, "@id", studentCourseFeeId);

                    await updateCommand.ExecuteNonQueryAsync();
                }
                else
                {
                    currentPaidAmount = request.Amount;

                    await using var insertFeeCommand = connection.CreateCommand();
                    insertFeeCommand.Transaction = transaction;
                    insertFeeCommand.CommandText = @"
INSERT INTO StudentCourseFees
    (StudentId, CourseId, TotalAmount, PaidAmount, Status, DueDate)
OUTPUT INSERTED.Id
VALUES
    (@studentId, @courseId, @totalAmount, @paidAmount, @status, @dueDate)";

                    AddParameter(insertFeeCommand, "@studentId", request.StudentId);
                    AddParameter(insertFeeCommand, "@courseId", request.CourseId);
                    AddParameter(insertFeeCommand, "@totalAmount", currentTotalAmount);
                    AddParameter(insertFeeCommand, "@paidAmount", currentPaidAmount);
                    AddParameter(insertFeeCommand, "@status", BuildStudentCourseFeeStatus(currentPaidAmount, currentTotalAmount));
                    AddParameter(insertFeeCommand, "@dueDate", request.DueDate);
                    var insertedId = await insertFeeCommand.ExecuteScalarAsync();
                    studentCourseFeeId = Convert.ToInt64(insertedId);
                }

                await using var insertPaymentCommand = connection.CreateCommand();
                insertPaymentCommand.Transaction = transaction;
                insertPaymentCommand.CommandText = @"
INSERT INTO StudentPayments
    (StudentCourseFeeId, Amount, PaymentMethod, PaidAt, Note)
VALUES
    (@studentCourseFeeId, @amount, @paymentMethod, @paidAt, @note)";

                AddParameter(insertPaymentCommand, "@studentCourseFeeId", studentCourseFeeId);
                AddParameter(insertPaymentCommand, "@amount", request.Amount);
                AddParameter(insertPaymentCommand, "@paymentMethod", string.IsNullOrWhiteSpace(request.PaymentMethod) ? "Tiền mặt" : request.PaymentMethod.Trim());
                AddParameter(insertPaymentCommand, "@paidAt", request.PaidAt == default ? now : request.PaidAt);
                AddParameter(insertPaymentCommand, "@note", request.Note?.Trim() ?? "");

                await insertPaymentCommand.ExecuteNonQueryAsync();
                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
            finally
            {
                if (shouldCloseConnection)
                {
                    await connection.CloseAsync();
                }
            }
        }

        private async Task<FinanceStudentPaymentHistoryViewModel?> BuildStudentPaymentHistoryViewModelAsync(long studentCourseFeeId)
        {
            var fee = await BuildStudentCourseFeeSummaryAsync(studentCourseFeeId);
            if (fee == null)
            {
                return null;
            }

            return new FinanceStudentPaymentHistoryViewModel
            {
                Fee = fee,
                Payments = await LoadStudentPaymentItemsAsync(studentCourseFeeId)
            };
        }

        private async Task<FinanceStudentCourseFeeResponse?> BuildStudentCourseFeeSummaryAsync(long studentCourseFeeId)
        {
            return await _context.StudentCourseFees
                .AsNoTracking()
                .Where(t => t.Id == studentCourseFeeId)
                .Join(
                    _context.Students.AsNoTracking(),
                    fee => fee.StudentId,
                    student => student.Id,
                    (fee, student) => new
                    {
                        Fee = fee,
                        student.UserId
                    })
                .Join(
                    _context.Users.AsNoTracking(),
                    item => item.UserId,
                    user => user.Id,
                    (item, user) => new
                    {
                        item.Fee,
                        StudentName = user.FullName
                    })
                .Join(
                    _context.Courses.AsNoTracking(),
                    item => item.Fee.CourseId,
                    course => course.Id,
                    (item, course) => new FinanceStudentCourseFeeResponse
                    {
                        Id = item.Fee.Id,
                        StudentCode = "HV" + item.Fee.StudentId.ToString("000"),
                        StudentName = item.StudentName,
                        CourseCode = course.CourseCode,
                        CourseName = course.CourseName,
                        TotalAmountText = FormatMoney(item.Fee.TotalAmount),
                        PaidAmountText = FormatMoney(item.Fee.PaidAmount),
                        RemainingAmountText = FormatMoney(item.Fee.RemainingAmount),
                        Status = item.Fee.Status,
                        StatusText = BuildStudentCourseFeeStatusText(item.Fee.Status),
                        StatusClass = BuildStudentCourseFeeStatusClass(item.Fee.Status),
                        DueDateText = item.Fee.DueDate.HasValue ? item.Fee.DueDate.Value.ToString("dd/MM/yyyy") : "Chưa đặt hạn"
                    })
                .FirstOrDefaultAsync();
        }

        private async Task<List<FinanceStudentPaymentItemResponse>> LoadStudentPaymentItemsAsync(long studentCourseFeeId)
        {
            var result = new List<FinanceStudentPaymentItemResponse>();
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
    Id,
    StudentCourseFeeId,
    Amount,
    PaymentMethod,
    PaidAt,
    Note
FROM StudentPayments
WHERE StudentCourseFeeId = @studentCourseFeeId
ORDER BY PaidAt DESC, Id DESC";

                AddParameter(command, "@studentCourseFeeId", studentCourseFeeId);

                await using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var amount = reader.IsDBNull(2) ? 0 : Convert.ToDecimal(reader.GetValue(2));
                    var paidAt = reader.IsDBNull(4) ? DateTime.Now : Convert.ToDateTime(reader.GetValue(4));

                    result.Add(new FinanceStudentPaymentItemResponse
                    {
                        Id = Convert.ToInt64(reader.GetValue(0)),
                        StudentCourseFeeId = Convert.ToInt64(reader.GetValue(1)),
                        Amount = amount,
                        AmountText = FormatMoney(amount),
                        PaymentMethod = reader.IsDBNull(3) ? "" : Convert.ToString(reader.GetValue(3)) ?? "",
                        PaidAt = paidAt,
                        PaidAtText = paidAt.ToString("dd/MM/yyyy HH:mm"),
                        Note = reader.IsDBNull(5) ? "" : Convert.ToString(reader.GetValue(5)) ?? ""
                    });
                }
            }
            finally
            {
                if (shouldCloseConnection)
                {
                    await connection.CloseAsync();
                }
            }

            return result;
        }

        private async Task<FinanceEditStudentPaymentRequest?> LoadEditStudentPaymentRequestAsync(long studentPaymentId)
        {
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
SELECT TOP 1
    Id,
    StudentCourseFeeId,
    Amount,
    PaymentMethod,
    PaidAt,
    Note
FROM StudentPayments
WHERE Id = @id";

                AddParameter(command, "@id", studentPaymentId);

                await using var reader = await command.ExecuteReaderAsync();
                if (!await reader.ReadAsync())
                {
                    return null;
                }

                return new FinanceEditStudentPaymentRequest
                {
                    Id = Convert.ToInt64(reader.GetValue(0)),
                    StudentCourseFeeId = Convert.ToInt64(reader.GetValue(1)),
                    Amount = reader.IsDBNull(2) ? 0 : Convert.ToDecimal(reader.GetValue(2)),
                    PaymentMethod = reader.IsDBNull(3) ? "" : Convert.ToString(reader.GetValue(3)) ?? "",
                    PaidAt = reader.IsDBNull(4) ? DateTime.Now : Convert.ToDateTime(reader.GetValue(4)),
                    Note = reader.IsDBNull(5) ? "" : Convert.ToString(reader.GetValue(5)) ?? ""
                };
            }
            finally
            {
                if (shouldCloseConnection)
                {
                    await connection.CloseAsync();
                }
            }
        }

        private async Task UpdateStudentPaymentAsync(FinanceEditStudentPaymentRequest request)
        {
            var connection = _context.Database.GetDbConnection();
            var shouldCloseConnection = connection.State != ConnectionState.Open;

            if (shouldCloseConnection)
            {
                await connection.OpenAsync();
            }

            await using var transaction = await connection.BeginTransactionAsync();
            try
            {
                await using (var updatePaymentCommand = connection.CreateCommand())
                {
                    updatePaymentCommand.Transaction = transaction;
                    updatePaymentCommand.CommandText = @"
UPDATE StudentPayments
SET
    Amount = @amount,
    PaymentMethod = @paymentMethod,
    PaidAt = @paidAt,
    Note = @note
WHERE Id = @id";

                    AddParameter(updatePaymentCommand, "@amount", request.Amount);
                    AddParameter(updatePaymentCommand, "@paymentMethod", string.IsNullOrWhiteSpace(request.PaymentMethod) ? "Tiền mặt" : request.PaymentMethod.Trim());
                    AddParameter(updatePaymentCommand, "@paidAt", request.PaidAt);
                    AddParameter(updatePaymentCommand, "@note", request.Note?.Trim() ?? "");
                    AddParameter(updatePaymentCommand, "@id", request.Id);

                    await updatePaymentCommand.ExecuteNonQueryAsync();
                }

                decimal totalAmount = 0;
                await using (var totalCommand = connection.CreateCommand())
                {
                    totalCommand.Transaction = transaction;
                    totalCommand.CommandText = "SELECT TotalAmount FROM StudentCourseFees WHERE Id = @id";
                    AddParameter(totalCommand, "@id", request.StudentCourseFeeId);

                    var value = await totalCommand.ExecuteScalarAsync();
                    totalAmount = value == null || value == DBNull.Value ? 0 : Convert.ToDecimal(value);
                }

                decimal paidAmount = 0;
                await using (var paidCommand = connection.CreateCommand())
                {
                    paidCommand.Transaction = transaction;
                    paidCommand.CommandText = "SELECT COALESCE(SUM(Amount), 0) FROM StudentPayments WHERE StudentCourseFeeId = @studentCourseFeeId";
                    AddParameter(paidCommand, "@studentCourseFeeId", request.StudentCourseFeeId);

                    var value = await paidCommand.ExecuteScalarAsync();
                    paidAmount = value == null || value == DBNull.Value ? 0 : Convert.ToDecimal(value);
                }

                await using (var updateFeeCommand = connection.CreateCommand())
                {
                    updateFeeCommand.Transaction = transaction;
                    updateFeeCommand.CommandText = @"
UPDATE StudentCourseFees
SET
    PaidAmount = @paidAmount,
    Status = @status
WHERE Id = @id";

                    AddParameter(updateFeeCommand, "@paidAmount", paidAmount);
                    AddParameter(updateFeeCommand, "@status", BuildStudentCourseFeeStatus(paidAmount, totalAmount));
                    AddParameter(updateFeeCommand, "@id", request.StudentCourseFeeId);

                    await updateFeeCommand.ExecuteNonQueryAsync();
                }

                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
            finally
            {
                if (shouldCloseConnection)
                {
                    await connection.CloseAsync();
                }
            }
        }

        private async Task<FinanceStudentTuitionReportViewModel> BuildStudentTuitionReportViewModelAsync(long? courseId, long? classId)
        {
            var courses = await _context.Courses
                .AsNoTracking()
                .OrderBy(t => t.CourseName)
                .Select(t => new FinanceCourseOptionResponse
                {
                    Id = t.Id,
                    CourseCode = t.CourseCode,
                    CourseName = t.CourseName,
                    Price = t.Price,
                    PriceText = FormatMoney(t.Price)
                })
                .ToListAsync();

            var classes = await _context.Classes
                .AsNoTracking()
                .Join(
                    _context.Courses.AsNoTracking(),
                    currentClass => currentClass.CourseId,
                    course => course.Id,
                    (currentClass, course) => new FinanceClassOptionResponse
                    {
                        Id = currentClass.Id,
                        CourseId = course.Id,
                        ClassName = currentClass.ClassName,
                        CourseName = course.CourseName
                    })
                .OrderBy(t => t.CourseName)
                .ThenBy(t => t.ClassName)
                .ToListAsync();

            var rows = await LoadStudentTuitionRowsAsync(courseId, classId);

            return new FinanceStudentTuitionReportViewModel
            {
                CourseId = courseId,
                ClassId = classId,
                CourseOptions = courses,
                ClassOptions = classes,
                Rows = rows,
                StudentCount = rows.Select(t => t.StudentId).Distinct().Count(),
                TotalExpectedText = FormatMoney(rows.Sum(t => t.TotalAmount)),
                TotalPaidText = FormatMoney(rows.Sum(t => t.PaidAmount)),
                TotalRemainingText = FormatMoney(rows.Sum(t => t.RemainingAmount))
            };
        }

        private async Task<List<FinanceStudentTuitionRowResponse>> LoadStudentTuitionRowsAsync(long? courseId, long? classId)
        {
            var rows = new List<FinanceStudentTuitionRowResponse>();
            var connection = _context.Database.GetDbConnection();
            var shouldCloseConnection = connection.State != ConnectionState.Open;

            if (shouldCloseConnection)
            {
                await connection.OpenAsync();
            }

            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = classId.HasValue
                    ? @"
SELECT
    s.Id AS StudentId,
    c.Id AS CourseId,
    cl.Id AS ClassId,
    fee.Id AS StudentCourseFeeId,
    u.FullName,
    u.Phone,
    c.CourseCode,
    c.CourseName,
    cl.ClassName,
    COALESCE(fee.TotalAmount, CONVERT(decimal(18, 2), c.Price)) AS TotalAmount,
    COALESCE(fee.PaidAmount, 0) AS PaidAmount,
    CASE WHEN fee.Id IS NULL THEN CONVERT(decimal(18, 2), c.Price) ELSE fee.RemainingAmount END AS RemainingAmount,
    COALESCE(fee.Status, 'Unpaid') AS Status,
    COALESCE(pay.PaymentCount, 0) AS PaymentCount,
    latest.PaidAt AS LatestPaidAt,
    latest.Amount AS LatestAmount,
    latest.PaymentMethod AS LatestPaymentMethod
FROM Enrollments e
INNER JOIN Classes cl ON e.ClassId = cl.Id
INNER JOIN Courses c ON cl.CourseId = c.Id
INNER JOIN Students s ON e.StudentId = s.Id
INNER JOIN Users u ON s.UserId = u.Id
LEFT JOIN StudentCourseFees fee ON fee.StudentId = s.Id AND fee.CourseId = c.Id
OUTER APPLY (
    SELECT COUNT(1) AS PaymentCount
    FROM StudentPayments payment
    WHERE payment.StudentCourseFeeId = fee.Id
) pay
OUTER APPLY (
    SELECT TOP 1 payment.Amount, payment.PaidAt, payment.PaymentMethod
    FROM StudentPayments payment
    WHERE payment.StudentCourseFeeId = fee.Id
    ORDER BY payment.PaidAt DESC, payment.Id DESC
) latest
WHERE cl.Id = @classId
  AND (@courseId IS NULL OR c.Id = @courseId)
ORDER BY c.CourseName, cl.ClassName, u.FullName"
                    : @"
WITH StudentCourseSource AS (
    SELECT DISTINCT registration.StudentId, scheduleGroup.CourseId
    FROM CourseRegistrations registration
    INNER JOIN CourseScheduleGroups scheduleGroup ON registration.CourseScheduleGroupId = scheduleGroup.Id
    WHERE registration.Status <> 'Cancelled'

    UNION

    SELECT DISTINCT fee.StudentId, fee.CourseId
    FROM StudentCourseFees fee

    UNION

    SELECT DISTINCT enrollment.StudentId, classRow.CourseId
    FROM Enrollments enrollment
    INNER JOIN Classes classRow ON enrollment.ClassId = classRow.Id
)
SELECT
    s.Id AS StudentId,
    c.Id AS CourseId,
    classInfo.ClassId,
    fee.Id AS StudentCourseFeeId,
    u.FullName,
    u.Phone,
    c.CourseCode,
    c.CourseName,
    COALESCE(classInfo.ClassName, 'Chưa xếp lớp') AS ClassName,
    COALESCE(fee.TotalAmount, CONVERT(decimal(18, 2), c.Price)) AS TotalAmount,
    COALESCE(fee.PaidAmount, 0) AS PaidAmount,
    CASE WHEN fee.Id IS NULL THEN CONVERT(decimal(18, 2), c.Price) ELSE fee.RemainingAmount END AS RemainingAmount,
    COALESCE(fee.Status, 'Unpaid') AS Status,
    COALESCE(pay.PaymentCount, 0) AS PaymentCount,
    latest.PaidAt AS LatestPaidAt,
    latest.Amount AS LatestAmount,
    latest.PaymentMethod AS LatestPaymentMethod
FROM StudentCourseSource src
INNER JOIN Students s ON src.StudentId = s.Id
INNER JOIN Users u ON s.UserId = u.Id
INNER JOIN Courses c ON src.CourseId = c.Id
OUTER APPLY (
    SELECT TOP 1 classRow.Id AS ClassId, classRow.ClassName
    FROM Enrollments enrollment
    INNER JOIN Classes classRow ON enrollment.ClassId = classRow.Id
    WHERE enrollment.StudentId = src.StudentId AND classRow.CourseId = src.CourseId
    ORDER BY classRow.Id DESC
) classInfo
LEFT JOIN StudentCourseFees fee ON fee.StudentId = s.Id AND fee.CourseId = c.Id
OUTER APPLY (
    SELECT COUNT(1) AS PaymentCount
    FROM StudentPayments payment
    WHERE payment.StudentCourseFeeId = fee.Id
) pay
OUTER APPLY (
    SELECT TOP 1 payment.Amount, payment.PaidAt, payment.PaymentMethod
    FROM StudentPayments payment
    WHERE payment.StudentCourseFeeId = fee.Id
    ORDER BY payment.PaidAt DESC, payment.Id DESC
) latest
WHERE (@courseId IS NULL OR c.Id = @courseId)
ORDER BY c.CourseName, u.FullName";

                AddParameter(command, "@courseId", courseId);
                AddParameter(command, "@classId", classId);

                await using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var totalAmount = reader.IsDBNull(9) ? 0 : Convert.ToDecimal(reader.GetValue(9));
                    var paidAmount = reader.IsDBNull(10) ? 0 : Convert.ToDecimal(reader.GetValue(10));
                    var remainingAmount = reader.IsDBNull(11) ? Math.Max(totalAmount - paidAmount, 0) : Convert.ToDecimal(reader.GetValue(11));
                    var status = BuildStudentCourseFeeStatus(paidAmount, totalAmount);
                    var paymentCount = reader.IsDBNull(13) ? 0 : Convert.ToInt32(reader.GetValue(13));
                    var latestPaidAt = reader.IsDBNull(14) ? (DateTime?)null : Convert.ToDateTime(reader.GetValue(14));
                    var latestAmount = reader.IsDBNull(15) ? 0 : Convert.ToDecimal(reader.GetValue(15));
                    var latestMethod = reader.IsDBNull(16) ? "" : Convert.ToString(reader.GetValue(16)) ?? "";

                    rows.Add(new FinanceStudentTuitionRowResponse
                    {
                        StudentId = Convert.ToInt64(reader.GetValue(0)),
                        CourseId = Convert.ToInt64(reader.GetValue(1)),
                        ClassId = reader.IsDBNull(2) ? null : Convert.ToInt64(reader.GetValue(2)),
                        StudentCourseFeeId = reader.IsDBNull(3) ? null : Convert.ToInt64(reader.GetValue(3)),
                        StudentName = reader.IsDBNull(4) ? "" : Convert.ToString(reader.GetValue(4)) ?? "",
                        Phone = reader.IsDBNull(5) ? "" : Convert.ToString(reader.GetValue(5)) ?? "",
                        CourseCode = reader.IsDBNull(6) ? "" : Convert.ToString(reader.GetValue(6)) ?? "",
                        CourseName = reader.IsDBNull(7) ? "" : Convert.ToString(reader.GetValue(7)) ?? "",
                        ClassName = reader.IsDBNull(8) ? "" : Convert.ToString(reader.GetValue(8)) ?? "",
                        StudentCode = "HV" + Convert.ToInt64(reader.GetValue(0)).ToString("000"),
                        TotalAmount = totalAmount,
                        PaidAmount = paidAmount,
                        RemainingAmount = remainingAmount,
                        TotalAmountText = FormatMoney(totalAmount),
                        PaidAmountText = FormatMoney(paidAmount),
                        RemainingAmountText = FormatMoney(remainingAmount),
                        Status = status,
                        StatusText = BuildStudentCourseFeeStatusText(status),
                        StatusClass = BuildStudentCourseFeeStatusClass(status),
                        PaymentCount = paymentCount,
                        LatestPaymentText = latestPaidAt.HasValue
                            ? FormatMoney(latestAmount) + " - " + latestPaidAt.Value.ToString("dd/MM/yyyy HH:mm") + (string.IsNullOrWhiteSpace(latestMethod) ? "" : " - " + latestMethod)
                            : "Chưa có lần nạp"
                    });
                }
            }
            finally
            {
                if (shouldCloseConnection)
                {
                    await connection.CloseAsync();
                }
            }

            return rows;
        }

        private async Task<FinanceIndexViewModel> BuildFinanceIndexViewModelAsync(string? salaryMonth, long? teacherId)
        {
            var selectedMonth = ResolveSalaryMonth(salaryMonth);
            var monthStart = new DateOnly(selectedMonth.Year, selectedMonth.Month, 1);
            var monthEnd = monthStart.AddMonths(1).AddDays(-1);
            var monthStartDateTime = monthStart.ToDateTime(TimeOnly.MinValue);
            var monthEndExclusiveDateTime = monthEnd.AddDays(1).ToDateTime(TimeOnly.MinValue);

            var allTeacherOptions = await _context.Teachers
                .AsNoTracking()
                .Include(t => t.User)
                .OrderBy(t => t.User.FullName)
                .Select(t => new FinanceTeacherOptionResponse
                {
                    Id = t.Id,
                    Name = t.User.FullName
                })
                .ToListAsync();

            var attendanceRows = await LoadTeacherAttendancesByDateRangeAsync(monthStartDateTime, monthEndExclusiveDateTime);
            if (teacherId.HasValue)
            {
                attendanceRows = attendanceRows
                    .Where(t => t.TeacherId == teacherId.Value)
                    .ToList();
            }

            var teacherIds = attendanceRows
                .Select(t => t.TeacherId)
                .Distinct()
                .ToList();

            if (teacherId.HasValue && !teacherIds.Contains(teacherId.Value))
            {
                teacherIds.Add(teacherId.Value);
            }

            var teacherLookup = teacherIds.Count == 0
                ? new Dictionary<long, Teachers>()
                : await _context.Teachers
                    .AsNoTracking()
                    .Include(t => t.User)
                    .Where(t => teacherIds.Contains(t.Id))
                    .ToDictionaryAsync(t => t.Id, t => t);

            var classSessionIds = attendanceRows
                .Select(t => t.ClassSessionId)
                .Distinct()
                .ToList();

            var classSessionLookup = classSessionIds.Count == 0
                ? new Dictionary<long, ClassSessions>()
                : await _context.ClassSessions
                    .AsNoTracking()
                    .Where(t => classSessionIds.Contains(t.Id))
                    .ToDictionaryAsync(t => t.Id, t => t);

            var classIds = classSessionLookup.Values
                .Where(t => t.ClassId.HasValue)
                .Select(t => t.ClassId!.Value)
                .Distinct()
                .ToList();

            var classLookup = classIds.Count == 0
                ? new Dictionary<long, Classes>()
                : await _context.Classes
                    .AsNoTracking()
                    .Where(t => classIds.Contains(t.Id))
                    .ToDictionaryAsync(t => t.Id, t => t);

            var courseIds = classLookup.Values
                .Select(t => t.CourseId)
                .Distinct()
                .ToList();

            var courseLookup = courseIds.Count == 0
                ? new Dictionary<long, Courses>()
                : await _context.Courses
                    .AsNoTracking()
                    .Where(t => courseIds.Contains(t.Id))
                    .ToDictionaryAsync(t => t.Id, t => t);

            var scheduleGroupIds = classLookup.Values
                .Select(t => t.ScheduleGroupId)
                .Distinct()
                .ToList();
            var courseScheduleRows = scheduleGroupIds.Count == 0
                ? new List<CourseSchedules>()
                : await _context.CourseSchedules
                    .AsNoTracking()
                    .Where(t => scheduleGroupIds.Contains(t.ScheduleGroupId))
                    .ToListAsync();
            var scheduleLookup = new Dictionary<long, CourseSchedules>();
            foreach (var classSession in classSessionLookup.Values)
            {
                if (!classSession.ClassId.HasValue ||
                    !classLookup.TryGetValue(classSession.ClassId.Value, out var currentClass))
                {
                    continue;
                }

                var dayOfWeek = MapDayOfWeek(classSession.StudyDate.DayOfWeek);
                var schedule = courseScheduleRows
                    .Where(t => t.ScheduleGroupId == currentClass.ScheduleGroupId && t.DayOfWeek == dayOfWeek)
                    .OrderBy(t => t.StartTime)
                    .FirstOrDefault();
                if (schedule != null)
                {
                    scheduleLookup[classSession.Id] = schedule;
                }
            }

            var savedSalaryLookup = await LoadSavedTeacherSalaryLookupAsync(selectedMonth);
            var salaryAttendances = BuildTeacherSalaryAttendanceResponses(
                attendanceRows,
                teacherLookup,
                classSessionLookup,
                classLookup,
                courseLookup,
                scheduleLookup);

            var teacherSalaries = BuildTeacherSalaryResponses(teacherLookup, salaryAttendances, savedSalaryLookup);
            var totalHours = teacherSalaries.Sum(t => t.TotalTeachingHours);
            var totalSalary = teacherSalaries.Sum(t => t.TotalSalary);
            var hourlyRateRows = teacherSalaries.Where(t => t.HourlyRate > 0).ToList();
            var averageHourlyRate = hourlyRateRows.Count == 0 ? 0 : hourlyRateRows.Average(t => t.HourlyRate);

            return new FinanceIndexViewModel
            {
                Filter = new FinanceFilterResponse
                {
                    SalaryMonth = selectedMonth.ToString("yyyy-MM"),
                    TeacherId = teacherId,
                    FromDate = monthStart,
                    ToDate = monthEnd,
                    PeriodText = monthStart.ToString("dd/MM/yyyy") + " - " + monthEnd.ToString("dd/MM/yyyy")
                },
                SalarySummary = new FinanceTeacherSalarySummaryResponse
                {
                    TotalTeachers = teacherSalaries.Count,
                    CompletedAttendanceCount = salaryAttendances.Count(t => t.IsValidForSalary),
                    IncompleteAttendanceCount = salaryAttendances.Count(t => !t.IsValidForSalary),
                    TotalTeachingHours = totalHours,
                    TotalTeachingHoursText = FormatHours(totalHours),
                    TotalSalary = totalSalary,
                    TotalSalaryText = FormatMoney(totalSalary),
                    AverageHourlyRateText = FormatMoney(averageHourlyRate) + " / giờ"
                },
                TeacherOptions = allTeacherOptions,
                TeacherSalaries = teacherSalaries,
                SalaryAttendances = salaryAttendances
            };
        }

        private async Task<FinanceStudentPaymentViewModel> BuildStudentPaymentViewModelAsync(FinanceStudentPaymentRequest? request = null)
        {
            request ??= new FinanceStudentPaymentRequest
            {
                PaidAt = DateTime.Now,
                PaymentMethod = "Tiền mặt"
            };
            if (request.PaidAt == default)
            {
                request.PaidAt = DateTime.Now;
            }

            if (string.IsNullOrWhiteSpace(request.PaymentMethod))
            {
                request.PaymentMethod = "Tiền mặt";
            }

            var registeredCourseRows = await _context.CourseRegistrations
                .AsNoTracking()
                .Where(t => t.Status != "Cancelled")
                .Join(
                    _context.CourseScheduleGroups.AsNoTracking(),
                    registration => registration.CourseScheduleGroupId,
                    group => group.Id,
                    (registration, group) => new
                    {
                        registration.StudentId,
                        group.CourseId
                    })
                .Join(
                    _context.Courses.AsNoTracking(),
                    item => item.CourseId,
                    course => course.Id,
                    (item, course) => new
                    {
                        item.StudentId,
                        course.Id,
                        course.CourseCode,
                        course.CourseName,
                        course.Price
                    })
                .Distinct()
                .ToListAsync();

            var courses = registeredCourseRows
                .OrderBy(t => t.StudentId)
                .ThenBy(t => t.CourseName)
                .Select(t => new FinanceCourseOptionResponse
                {
                    StudentId = t.StudentId,
                    Id = t.Id,
                    CourseCode = t.CourseCode,
                    CourseName = t.CourseName,
                    Price = t.Price,
                    PriceText = FormatMoney(t.Price)
                })
                .ToList();

            var registeredStudentIds = courses
                .Select(t => t.StudentId)
                .Distinct()
                .ToList();

            var students = registeredStudentIds.Count == 0
                ? new List<FinanceStudentOptionResponse>()
                : await _context.Students
                    .AsNoTracking()
                    .Include(t => t.User)
                    .Where(t => registeredStudentIds.Contains(t.Id) && t.User.Role == "Student")
                    .OrderBy(t => t.User.FullName)
                    .Select(t => new FinanceStudentOptionResponse
                    {
                        Id = t.Id,
                        StudentCode = "HV" + t.Id.ToString("000"),
                        FullName = t.User.FullName,
                        Phone = t.User.Phone
                    })
                    .ToListAsync();

            var selectedCourse = courses.FirstOrDefault(t => t.StudentId == request.StudentId && t.Id == request.CourseId);
            if (selectedCourse != null)
            {
                request.TotalAmount = selectedCourse.Price;
            }

            var recentFees = await _context.StudentCourseFees
                .AsNoTracking()
                .Join(
                    _context.Students.AsNoTracking(),
                    fee => fee.StudentId,
                    student => student.Id,
                    (fee, student) => new
                    {
                        Fee = fee,
                        student.UserId
                    })
                .Join(
                    _context.Users.AsNoTracking(),
                    item => item.UserId,
                    user => user.Id,
                    (item, user) => new
                    {
                        item.Fee,
                        StudentName = user.FullName
                    })
                .Join(
                    _context.Courses.AsNoTracking(),
                    item => item.Fee.CourseId,
                    course => course.Id,
                    (item, course) => new FinanceStudentCourseFeeResponse
                    {
                        Id = item.Fee.Id,
                        StudentCode = "HV" + item.Fee.StudentId.ToString("000"),
                        StudentName = item.StudentName,
                        CourseCode = course.CourseCode,
                        CourseName = course.CourseName,
                        TotalAmountText = FormatMoney(item.Fee.TotalAmount),
                        PaidAmountText = FormatMoney(item.Fee.PaidAmount),
                        RemainingAmountText = FormatMoney(item.Fee.RemainingAmount),
                        Status = item.Fee.Status,
                        StatusText = BuildStudentCourseFeeStatusText(item.Fee.Status),
                        StatusClass = BuildStudentCourseFeeStatusClass(item.Fee.Status),
                        DueDateText = item.Fee.DueDate.HasValue ? item.Fee.DueDate.Value.ToString("dd/MM/yyyy") : "Chưa đặt hạn"
                    })
                .OrderByDescending(t => t.Id)
                .Take(8)
                .ToListAsync();

            return new FinanceStudentPaymentViewModel
            {
                Request = request,
                StudentOptions = students,
                CourseOptions = courses,
                RecentFees = recentFees
            };
        }

        private static List<FinanceTeacherSalaryAttendanceResponse> BuildTeacherSalaryAttendanceResponses(
            List<TeacherAttendances> attendanceRows,
            Dictionary<long, Teachers> teacherLookup,
            Dictionary<long, ClassSessions> classSessionLookup,
            Dictionary<long, Classes> classLookup,
            Dictionary<long, Courses> courseLookup,
            Dictionary<long, CourseSchedules> scheduleLookup)
        {
            return attendanceRows
                .OrderBy(t => t.CheckInAt)
                .Select(attendance =>
                {
                    teacherLookup.TryGetValue(attendance.TeacherId, out var teacher);
                    classSessionLookup.TryGetValue(attendance.ClassSessionId, out var classSession);

                    Classes? currentClass = null;
                    Courses? course = null;
                    if (classSession?.ClassId.HasValue == true)
                    {
                        classLookup.TryGetValue(classSession.ClassId.Value, out currentClass);
                        if (currentClass != null)
                        {
                            courseLookup.TryGetValue(currentClass.CourseId, out course);
                        }
                    }

                    var status = NormalizeTeacherAttendanceStatus(attendance.Status);
                    var hasValidTime = status == "Completed" &&
                                       attendance.CheckInAt != default &&
                                       attendance.CheckOutAt.HasValue &&
                                       attendance.CheckOutAt.Value > attendance.CheckInAt;
                    var paidHours = hasValidTime
                        ? CalculatePaidTeachingHours(attendance, classSession, scheduleLookup)
                        : 0;
                    var isValidForSalary = paidHours >= MinimumPaidTeachingHours;
                    var workedHours = isValidForSalary ? paidHours : 0;
                    var hourlyRate = course?.TeacherSalary > 0
                        ? course.TeacherSalary
                        : 0;
                    var salaryAmount = Math.Round(workedHours * hourlyRate, 0);

                    return new FinanceTeacherSalaryAttendanceResponse
                    {
                        AttendanceId = attendance.Id,
                        TeacherId = attendance.TeacherId,
                        TeacherCode = FormatTeacherCode(attendance.TeacherId),
                        TeacherName = teacher?.User?.FullName ?? "Chưa cập nhật giáo viên",
                        ClassName = currentClass?.ClassName ?? "Chưa xác định lớp",
                        CourseName = course?.CourseName ?? "Chưa xác định khóa học",
                        CourseCode = course?.CourseCode ?? "",
                        SessionText = classSession == null
                            ? "Chưa xác định buổi học"
                            : "Buổi " + classSession.SessionNumber + " - " + classSession.StudyDate.ToString("dd/MM/yyyy"),
                        CheckInAtText = attendance.CheckInAt == default ? "Chưa chấm công vào" : attendance.CheckInAt.ToString("HH:mm dd/MM/yyyy"),
                        CheckOutAtText = attendance.CheckOutAt.HasValue ? attendance.CheckOutAt.Value.ToString("HH:mm dd/MM/yyyy") : "Chưa chấm công ra",
                        WorkedHours = workedHours,
                        HourlyRate = hourlyRate,
                        SalaryAmount = salaryAmount,
                        WorkedHoursText = FormatHours(workedHours),
                        HourlyRateText = FormatMoney(hourlyRate) + " / giờ",
                        SalaryAmountText = FormatMoney(salaryAmount),
                        AttendanceStatus = status,
                        AttendanceStatusText = BuildAttendanceStatusText(status, isValidForSalary),
                        AttendanceStatusClass = BuildAttendanceStatusClass(status, isValidForSalary),
                        IsValidForSalary = isValidForSalary
                    };
                })
                .ToList();
        }

        private static List<FinanceTeacherSalaryResponse> BuildTeacherSalaryResponses(
            Dictionary<long, Teachers> teacherLookup,
            List<FinanceTeacherSalaryAttendanceResponse> attendanceRows,
            Dictionary<long, SavedTeacherSalaryResponse> savedSalaryLookup)
        {
            return teacherLookup.Values
                .OrderBy(t => t.User.FullName)
                .Select(teacher =>
                {
                    var teacherAttendanceRows = attendanceRows
                        .Where(t => t.TeacherId == teacher.Id)
                        .ToList();
                    var validRows = teacherAttendanceRows
                        .Where(t => t.IsValidForSalary)
                        .ToList();
                    var totalHours = validRows.Sum(t => t.WorkedHours);
                    var totalSalary = validRows.Sum(t => t.SalaryAmount);
                    var averageHourlyRate = validRows.Count == 0
                        ? 0
                        : Math.Round(validRows.Average(t => t.HourlyRate), 0);

                    savedSalaryLookup.TryGetValue(teacher.Id, out var savedSalary);
                    var status = savedSalary?.Status ?? (totalHours > 0 ? "AutoCalculated" : "NoAttendance");

                    return new FinanceTeacherSalaryResponse
                    {
                        TeacherId = teacher.Id,
                        TeacherCode = FormatTeacherCode(teacher.Id),
                        TeacherName = teacher.User?.FullName ?? "Chưa cập nhật giáo viên",
                        TeacherAvatar = teacher.User?.Avatar ?? "",
                        Specialization = teacher.Specialization ?? "",
                        HourlyRate = averageHourlyRate,
                        HourlyRateText = FormatMoney(averageHourlyRate) + " / giờ",
                        TotalTeachingHours = totalHours,
                        TotalTeachingHoursText = FormatHours(totalHours),
                        TotalSalary = totalSalary,
                        TotalSalaryText = FormatMoney(totalSalary),
                        CompletedAttendanceCount = validRows.Count,
                        IncompleteAttendanceCount = teacherAttendanceRows.Count - validRows.Count,
                        SalaryStatus = status,
                        SalaryStatusText = BuildSalaryStatusText(status),
                        SalaryStatusClass = BuildSalaryStatusClass(status),
                        PaidAtText = savedSalary?.PaidAt.HasValue == true ? savedSalary.PaidAt.Value.ToString("dd/MM/yyyy HH:mm") : "",
                        Note = savedSalary?.Note ?? ""
                    };
                })
                .Where(t => t.TotalTeachingHours > 0 || t.IncompleteAttendanceCount > 0)
                .ToList();
        }

        private async Task<List<TeacherAttendances>> LoadTeacherAttendancesByDateRangeAsync(DateTime fromDate, DateTime toDate)
        {
            var items = new List<TeacherAttendances>();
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
    Id,
    ClassSessionId,
    TeacherId,
    TRY_CONVERT(datetime, CheckInAt) AS CheckInAt,
    TRY_CONVERT(datetime, CheckOutAt) AS CheckOutAt,
    Status,
    TRY_CONVERT(datetime, CreatedAt) AS CreatedAt,
    TRY_CONVERT(datetime, UpdatedAt) AS UpdatedAt
FROM TeacherAttendances
WHERE
    (TRY_CONVERT(datetime, CheckInAt) >= @fromDate AND TRY_CONVERT(datetime, CheckInAt) < @toDate)
    OR (TRY_CONVERT(datetime, CheckOutAt) >= @fromDate AND TRY_CONVERT(datetime, CheckOutAt) < @toDate)
    OR (TRY_CONVERT(datetime, CreatedAt) >= @fromDate AND TRY_CONVERT(datetime, CreatedAt) < @toDate)";

                AddParameter(command, "@fromDate", fromDate);
                AddParameter(command, "@toDate", toDate);

                await using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    items.Add(new TeacherAttendances
                    {
                        Id = reader.GetInt64(0),
                        ClassSessionId = reader.GetInt64(1),
                        TeacherId = reader.GetInt64(2),
                        CheckInAt = reader.IsDBNull(3) ? default : reader.GetDateTime(3),
                        CheckOutAt = reader.IsDBNull(4) ? null : reader.GetDateTime(4),
                        Status = reader.IsDBNull(5) ? "NotMarked" : reader.GetString(5),
                        CreatedAt = reader.IsDBNull(6) ? null : reader.GetDateTime(6),
                        UpdatedAt = reader.IsDBNull(7) ? null : reader.GetDateTime(7)
                    });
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

        private async Task<Dictionary<long, SavedTeacherSalaryResponse>> LoadSavedTeacherSalaryLookupAsync(DateOnly selectedMonth)
        {
            var result = new Dictionary<long, SavedTeacherSalaryResponse>();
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
    TeacherId,
    Status,
    TRY_CONVERT(datetime, PaidAt) AS PaidAt,
    Note
FROM TeacherSalaries
WHERE Months = @months";

                AddParameter(command, "@months", selectedMonth.ToString("yyyy-MM"));

                await using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var teacherId = reader.GetInt64(0);
                    result[teacherId] = new SavedTeacherSalaryResponse
                    {
                        TeacherId = teacherId,
                        Status = reader.IsDBNull(1) ? "Pending" : reader.GetString(1),
                        PaidAt = reader.IsDBNull(2) ? null : reader.GetDateTime(2),
                        Note = reader.IsDBNull(3) ? "" : reader.GetString(3)
                    };
                }
            }
            finally
            {
                if (shouldCloseConnection)
                {
                    await connection.CloseAsync();
                }
            }

            return result;
        }

        private async Task SaveTeacherSalaryResultsAsync(string salaryMonth, List<FinanceTeacherSalaryResponse> teacherSalaries)
        {
            var now = DateTime.Now;
            var connection = _context.Database.GetDbConnection();
            var shouldCloseConnection = connection.State != ConnectionState.Open;

            if (shouldCloseConnection)
            {
                await connection.OpenAsync();
            }

            await using var transaction = await connection.BeginTransactionAsync();
            try
            {
                foreach (var item in teacherSalaries)
                {
                    await using var command = connection.CreateCommand();
                    command.Transaction = transaction;
                    command.CommandText = @"
IF EXISTS (SELECT 1 FROM TeacherSalaries WHERE TeacherId = @teacherId AND Months = @months)
BEGIN
    UPDATE TeacherSalaries
    SET
        TotalTeachingHours = @totalTeachingHours,
        HourlyRate = @hourlyRate,
        TotalSalary = @totalSalary,
        Status = CASE WHEN Status = 'Paid' THEN Status ELSE @status END,
        Note = @note,
        UpdatedAt = @now
    WHERE TeacherId = @teacherId AND Months = @months
END
ELSE
BEGIN
    INSERT INTO TeacherSalaries
        (TeacherId, Months, TotalTeachingHours, HourlyRate, TotalSalary, Status, Note, CreatedAt, UpdatedAt)
    VALUES
        (@teacherId, @months, @totalTeachingHours, @hourlyRate, @totalSalary, @status, @note, @now, @now)
END";

                    AddParameter(command, "@teacherId", item.TeacherId);
                    AddParameter(command, "@months", salaryMonth);
                    AddParameter(command, "@totalTeachingHours", item.TotalTeachingHours);
                    AddParameter(command, "@hourlyRate", item.HourlyRate);
                    AddParameter(command, "@totalSalary", item.TotalSalary);
                    AddParameter(command, "@status", "Pending");
                    AddParameter(command, "@note", "Tu dong tinh tu TeacherAttendances, gio cong duoc gioi han theo lich hoc.");
                    AddParameter(command, "@now", now);

                    await command.ExecuteNonQueryAsync();
                }

                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
            finally
            {
                if (shouldCloseConnection)
                {
                    await connection.CloseAsync();
                }
            }
        }

        private static decimal CalculatePaidTeachingHours(
            TeacherAttendances attendance,
            ClassSessions? classSession,
            Dictionary<long, CourseSchedules> scheduleLookup)
        {
            if (!attendance.CheckOutAt.HasValue ||
                attendance.CheckInAt == default ||
                attendance.CheckOutAt.Value <= attendance.CheckInAt)
            {
                return 0;
            }

            var paidStart = attendance.CheckInAt;
            var paidEnd = attendance.CheckOutAt.Value;

            if (classSession != null &&
                scheduleLookup.TryGetValue(attendance.ClassSessionId, out var schedule))
            {
                var scheduleStart = classSession.StudyDate.ToDateTime(schedule.StartTime);
                var scheduleEnd = classSession.StudyDate.ToDateTime(schedule.EndTime);
                var maximumScheduleEnd = scheduleStart.AddHours((double)MaximumPaidTeachingHours);

                if (scheduleEnd > maximumScheduleEnd)
                {
                    scheduleEnd = maximumScheduleEnd;
                }

                if (paidStart < scheduleStart)
                {
                    paidStart = scheduleStart;
                }

                if (paidEnd > scheduleEnd)
                {
                    paidEnd = scheduleEnd;
                }
            }
            else
            {
                var maximumPaidEnd = paidStart.AddHours((double)MaximumPaidTeachingHours);
                if (paidEnd > maximumPaidEnd)
                {
                    paidEnd = maximumPaidEnd;
                }
            }

            if (paidEnd <= paidStart)
            {
                return 0;
            }

            var totalHours = (decimal)(paidEnd - paidStart).TotalHours;
            return Math.Floor(totalHours * 100) / 100;
        }

        private static string MapDayOfWeek(DayOfWeek dayOfWeek)
        {
            return dayOfWeek switch
            {
                DayOfWeek.Monday => "Monday",
                DayOfWeek.Tuesday => "Tuesday",
                DayOfWeek.Wednesday => "Wednesday",
                DayOfWeek.Thursday => "Thursday",
                DayOfWeek.Friday => "Friday",
                DayOfWeek.Saturday => "Saturday",
                DayOfWeek.Sunday => "Sunday",
                _ => string.Empty
            };
        }

        private static DateOnly ResolveSalaryMonth(string? salaryMonth)
        {
            if (!string.IsNullOrWhiteSpace(salaryMonth))
            {
                var parts = salaryMonth.Split('-', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 2 &&
                    int.TryParse(parts[0], out var year) &&
                    int.TryParse(parts[1], out var month) &&
                    year >= 2000 &&
                    month >= 1 &&
                    month <= 12)
                {
                    return new DateOnly(year, month, 1);
                }
            }

            var now = DateTime.Now;
            return new DateOnly(now.Year, now.Month, 1);
        }

        private static string NormalizeTeacherAttendanceStatus(string? status)
        {
            return status switch
            {
                "CheckedIn" => "CheckedIn",
                "Completed" => "Completed",
                "Absent" => "Absent",
                _ => "NotMarked"
            };
        }

        private static string BuildAttendanceStatusText(string status, bool isValidForSalary)
        {
            if (isValidForSalary)
            {
                return "Đủ điều kiện tính lương";
            }

            return status switch
            {
                "CheckedIn" => "Thiếu giờ ra",
                "Absent" => "Vắng mặt",
                "Completed" => "Giờ chấm công không hợp lệ",
                _ => "Chưa hoàn tất chấm công"
            };
        }

        private static string BuildAttendanceStatusClass(string status, bool isValidForSalary)
        {
            if (isValidForSalary)
            {
                return "border-emerald-100 bg-emerald-50 text-emerald-700";
            }

            return status switch
            {
                "CheckedIn" => "border-blue-100 bg-blue-50 text-blue-700",
                "Absent" => "border-rose-100 bg-rose-50 text-rose-700",
                "Completed" => "border-amber-100 bg-amber-50 text-amber-700",
                _ => "border-slate-200 bg-slate-100 text-slate-600"
            };
        }

        private static string BuildSalaryStatusText(string status)
        {
            return status switch
            {
                "Pending" => "Chờ chi",
                "Paid" => "Đã chi",
                "AutoCalculated" => "Tạm tính",
                "NoAttendance" => "Chưa có giờ công",
                _ => status
            };
        }

        private static string BuildSalaryStatusClass(string status)
        {
            return status switch
            {
                "Pending" => "border-amber-100 bg-amber-50 text-amber-700",
                "Paid" => "border-emerald-100 bg-emerald-50 text-emerald-700",
                "AutoCalculated" => "border-blue-100 bg-blue-50 text-blue-700",
                "NoAttendance" => "border-slate-200 bg-slate-100 text-slate-600",
                _ => "border-slate-200 bg-slate-100 text-slate-600"
            };
        }

        private static string BuildStudentCourseFeeStatus(decimal paidAmount, decimal totalAmount)
        {
            if (paidAmount <= 0)
            {
                return "Unpaid";
            }

            if (paidAmount >= totalAmount)
            {
                return "Paid";
            }

            return "Partial";
        }

        private static string BuildStudentCourseFeeStatusText(string status)
        {
            return status switch
            {
                "Paid" => "Đã nộp đủ",
                "Partial" => "Nộp một phần",
                "Unpaid" => "Chưa nộp",
                _ => status
            };
        }

        private static string BuildStudentCourseFeeStatusClass(string status)
        {
            return status switch
            {
                "Paid" => "border-emerald-100 bg-emerald-50 text-emerald-700",
                "Partial" => "border-amber-100 bg-amber-50 text-amber-700",
                "Unpaid" => "border-slate-200 bg-slate-100 text-slate-600",
                _ => "border-slate-200 bg-slate-100 text-slate-600"
            };
        }

        private static string FormatTeacherCode(long teacherId)
        {
            return "GV" + teacherId.ToString("000");
        }

        private static string FormatMoney(decimal value)
        {
            return value.ToString("#,##0") + " đ";
        }

        private static string FormatHours(decimal value)
        {
            return value.ToString("#,##0.##") + " giờ";
        }

        private static void AddParameter(DbCommand command, string name, object? value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value ?? DBNull.Value;
            command.Parameters.Add(parameter);
        }

        private class SavedTeacherSalaryResponse
        {
            public long TeacherId { get; set; }
            public string Status { get; set; } = "";
            public DateTime? PaidAt { get; set; }
            public string Note { get; set; } = "";
        }
    }
}
