using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Admin.Models.Class;
using TTTA.Models;

namespace TTTA.Areas.Admin.Controllers
{
    [Area("Admin")]
    public class ClassController : Controller
    {
        private readonly DataContext _context;
        public ClassController(DataContext dataContext)
        {
            _context = dataContext;
        }
        [HttpGet]
        public async Task<IActionResult> Index(string? search, string? status, int page = 1, int pageSize = 6)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            var today = DateOnly.FromDateTime(DateTime.Now);
            var classesToActivate = await _context.Classes
                .Where(c => c.Status == "Planned" && c.StartDate <= today)
                .ToListAsync();

            if (classesToActivate.Count > 0)
            {
                var now = DateTime.Now;
                foreach (var item in classesToActivate)
                {
                    item.Status = "Active";
                    item.UpdatedAt = now;
                }

                await _context.SaveChangesAsync();
            }

            if (page < 1) page = 1;
            if (pageSize <= 0) pageSize = 6;

            var classQuery = _context.Classes.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();

                var matchedClassIdsByTeacher = await _context.Classes
                    .AsNoTracking()
                    .Where(c => c.TeacherId > 0)
                    .Join(
                        _context.Teachers.AsNoTracking().Include(t => t.User),
                        classes => classes.TeacherId,
                        teacher => teacher.Id,
                        (classes, teacher) => new
                        {
                            ClassId = classes.Id,
                            TeacherName = teacher.User.FullName
                        })
                    .Where(x => x.TeacherName.Contains(search))
                    .Select(x => x.ClassId)
                    .Distinct()
                    .ToListAsync();

                classQuery = classQuery.Where(c =>
                    c.ClassName.Contains(search) ||
                    matchedClassIdsByTeacher.Contains(c.Id));
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                status = status.Trim();
                classQuery = classQuery.Where(c => c.Status == status);
            }

            var totalItems = await classQuery.CountAsync();
            var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);
            if (totalPages > 0 && page > totalPages)
            {
                page = totalPages;
            }

            var activeCount = await classQuery.CountAsync(c => c.Status == "Active");
            var plannedCount = await classQuery.CountAsync(c => c.Status == "Planned");
            var pagedClasses = await classQuery
                .OrderBy(c => c.ClassName)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(c => new
                {
                    Id = c.Id,
                    CourseId = c.CourseId,
                    TeacherId = c.TeacherId,
                    ScheduleGroupId = c.ScheduleGroupId,
                    ClassName = c.ClassName,
                    Status = c.Status
                })
                .ToListAsync();

            var pagedClassIds = pagedClasses.Select(c => c.Id).ToList();
            var pagedCourseIds = pagedClasses.Select(c => c.CourseId).Distinct().ToList();
            var pagedTeacherIds = pagedClasses
                .Where(c => c.TeacherId > 0)
                .Select(c => c.TeacherId)
                .Distinct()
                .ToList();

            var teacherLookup = pagedTeacherIds.Count == 0
                ? new Dictionary<long, string>()
                : await _context.Teachers
                    .AsNoTracking()
                    .Include(t => t.User)
                    .Where(t => pagedTeacherIds.Contains(t.Id))
                    .ToDictionaryAsync(t => t.Id, t => t.User.FullName);

            var currentStudentCountLookup = pagedClassIds.Count == 0
                ? new Dictionary<long, int>()
                : await _context.Enrollments
                    .AsNoTracking()
                    .Where(e => pagedClassIds.Contains(e.ClassId))
                    .GroupBy(e => e.ClassId)
                    .Select(g => new
                    {
                        ClassId = g.Key,
                        Count = g.Select(x => x.StudentId).Distinct().Count()
                    })
                    .ToDictionaryAsync(x => x.ClassId, x => x.Count);

            var maxStudentLookup = pagedCourseIds.Count == 0
                ? new Dictionary<long, int>()
                : await _context.Courses
                    .AsNoTracking()
                    .Where(c => pagedCourseIds.Contains(c.Id))
                    .Select(c => new
                    {
                        c.Id,
                        c.MaxStudents
                    })
                    .ToDictionaryAsync(x => x.Id, x => x.MaxStudents);

            var scheduleLookup = new Dictionary<long, List<CourseScheduleItemView>>();
            if (pagedClassIds.Count > 0)
            {
                var scheduleItems = await _context.Classes
                    .AsNoTracking()
                    .Where(cs => pagedClassIds.Contains(cs.Id))
                    .Join(
                        _context.CourseSchedules.AsNoTracking(),
                        classes => classes.ScheduleGroupId,
                        courseSchedule => courseSchedule.ScheduleGroupId,
                        (classes, courseSchedule) => new
                        {
                            ClassId = classes.Id,
                            Id = classes.ScheduleGroupId,
                            courseSchedule.DayOfWeek,
                            courseSchedule.StartTime
                        })
                    .ToListAsync();

                scheduleLookup = scheduleItems
                    .GroupBy(s => s.ClassId)
                    .ToDictionary(
                        g => g.Key,
                        g => g
                            .OrderBy(s => GetDayOrder(s.DayOfWeek))
                            .ThenBy(s => s.StartTime)
                            .Select(s => new CourseScheduleItemView
                            {
                                Id = s.Id,
                                DayOfWeek = s.DayOfWeek,
                                StartTime = s.StartTime
                            })
                            .ToList());
            }

            var items = pagedClasses.Select(c => new ClassReponse
            {
                Id = c.Id,
                CourseId = c.CourseId,
                ClassName = c.ClassName,
                TeacherName = c.TeacherId > 0
                    ? teacherLookup.GetValueOrDefault(c.TeacherId, "Chưa cập nhật")
                    : "Chưa phân công",
                CountTeacherInClass = c.TeacherId > 0 ? 1 : 0,
                CurrentStudentCount = currentStudentCountLookup.GetValueOrDefault(c.Id),
                MaxStudents = maxStudentLookup.GetValueOrDefault(c.CourseId),
                Status = c.Status,
                Schedules = scheduleLookup.GetValueOrDefault(c.Id, new List<CourseScheduleItemView>())
            }).ToList();

            var model = new ClassIndexViewModel
            {
                Items = items,
                Search = search,
                Status = status,
                CurrentPage = page,
                PageSize = pageSize,
                TotalItems = totalItems,
                TotalPages = totalPages,
                ActiveCount = activeCount,
                PlannedCount = plannedCount,
            };

            return View(model);
        }
        private async Task<CreateClassViewModel> BuildCreateClassViewModelAsync(CreateClassRequest? request = null, bool excludeAssignedSchedules = false)
        {
            request ??= new CreateClassRequest();

            var courseItems = await _context.Courses
                .AsNoTracking()
                .OrderBy(c => c.CourseName)
                .Select(c => new
                {
                    c.Id,
                    c.CourseName,
                    c.CourseCode,
                    c.MinStudents,
                    c.MaxStudents
                })
                .ToListAsync();

            if (!request.CourseId.HasValue)
            {
                request.CourseId = courseItems.FirstOrDefault()?.Id;
            }

            var roomOptions = await _context.Rooms
                .AsNoTracking()
                .Where(r => r.Status)
                .OrderBy(r => r.RoomName)
                .Select(r => new CreateClassRoomResponse
                {
                    RoomId = r.Id,
                    RoomCode = r.RoomCode,
                    RoomName = r.RoomName,
                    Capacity = r.Capacity,
                    Location = r.Location,
                    Status = r.Status
                })
                .ToListAsync();

            var courseIds = courseItems.Select(c => c.Id).ToList();

            var scheduleGroups = courseIds.Count == 0
                ? new List<CourseScheduleGroups>()
                : await _context.Set<CourseScheduleGroups>()
                    .AsNoTracking()
                    .Where(sg => courseIds.Contains(sg.CourseId))
                    .OrderBy(sg => sg.Id)
                    .ToListAsync();

            var scheduleIds = scheduleGroups.Select(x => x.Id).ToList();
            var scheduleTeacherIds = scheduleGroups
                .Where(x => x.TeacherId.HasValue)
                .Select(x => x.TeacherId!.Value)
                .Distinct()
                .ToList();

            var scheduleTeacherLookup = scheduleTeacherIds.Count == 0
                ? new Dictionary<long, string>()
                : await _context.Teachers
                    .AsNoTracking()
                    .Include(t => t.User)
                    .Where(t => scheduleTeacherIds.Contains(t.Id))
                    .ToDictionaryAsync(t => t.Id, t => t.User.FullName);

            var assignedScheduleGroupIds = !excludeAssignedSchedules || scheduleIds.Count == 0
                ? new HashSet<long>()
                : (await _context.Classes
                    .AsNoTracking()
                    .Where(classes => scheduleIds.Contains(classes.ScheduleGroupId) &&
                                      classes.Status != "Completed" &&
                                      classes.Status != "Cancelled")
                    .Select(classes => classes.ScheduleGroupId)
                    .Distinct()
                    .ToListAsync())
                    .ToHashSet();

            var scheduleRows = scheduleIds.Count == 0
                ? new List<CreateClassScheduleLookupRow>()
                : await _context.CourseSchedules
                    .AsNoTracking()
                    .Where(cs => scheduleIds.Contains(cs.ScheduleGroupId))
                    .Select(cs => new CreateClassScheduleLookupRow
                    {
                        Id = cs.ScheduleGroupId,
                        DayOfWeek = cs.DayOfWeek,
                        StartTime = cs.StartTime,
                        EndTime = cs.EndTime
                    })
                    .ToListAsync();

            var scheduleRegistrationCounts = scheduleIds.Count == 0
                ? new Dictionary<long, int>()
                : await _context.CourseRegistrations
                    .AsNoTracking()
                    .Where(cr => scheduleIds.Contains(cr.CourseScheduleGroupId) &&
                                 cr.Status != "Cancelled" &&
                                 cr.Status != "Rejected")
                    .GroupBy(cr => cr.CourseScheduleGroupId)
                    .Select(g => new
                    {
                        CourseScheduleId = g.Key,
                        Count = g.Select(x => x.StudentId).Distinct().Count()
                    })
                    .ToDictionaryAsync(x => x.CourseScheduleId, x => x.Count);

            var registrationRows = scheduleIds.Count == 0
                ? new List<CreateClassRegistrationLookupRow>()
                : await _context.CourseRegistrations
                    .AsNoTracking()
                    .Where(cr => scheduleIds.Contains(cr.CourseScheduleGroupId) &&
                                 cr.Status != "Cancelled" &&
                                 cr.Status != "Rejected")
                    .Join(
                        _context.Set<CourseScheduleGroups>().AsNoTracking(),
                        registration => registration.CourseScheduleGroupId,
                        scheduleGroup => scheduleGroup.Id,
                        (registration, scheduleGroup) => new
                        {
                            registration.StudentId,
                            registration.Status,
                            scheduleGroup.CourseId,
                            ScheduleGroupId = scheduleGroup.Id
                        })
                    .Join(
                        _context.Students.AsNoTracking().Include(s => s.User),
                        item => item.StudentId,
                        student => student.Id,
                        (item, student) => new CreateClassRegistrationLookupRow
                        {
                            CourseId = item.CourseId,
                            ScheduleGroupId = item.ScheduleGroupId,
                            StudentId = student.Id,
                            StudentCode = student.User.Username ?? ("HV" + student.Id.ToString("0000")),
                            FullName = student.User.FullName,
                            Status = item.Status
                        })
                    .ToListAsync();

            var scheduleTextLookup = scheduleGroups.ToDictionary(
                g => g.Id,
                g => BuildGroupedScheduleText(
                    g.GroupName,
                    scheduleRows.Where(x => x.Id == g.Id).ToList()));

            foreach (var item in registrationRows)
            {
                item.ScheduleText = scheduleTextLookup.GetValueOrDefault(item.ScheduleGroupId, "Chua cap nhat");
            }

            var courseOptions = courseItems.Select(course =>
            {
                var schedules = scheduleGroups
                    .Where(s => s.CourseId == course.Id && !assignedScheduleGroupIds.Contains(s.Id))
                    .OrderBy(s => s.Id)
                    .Select(s => new CreateClassScheduleResponse
                    {
                        Id = s.Id,
                        TeacherId = s.TeacherId,
                        TeacherName = s.TeacherId.HasValue
                            ? scheduleTeacherLookup.GetValueOrDefault(s.TeacherId.Value, "Chua cap nhat")
                            : "Chua phan cong",
                        DayOfWeek = string.Join(", ", scheduleRows
                            .Where(x => x.Id == s.Id)
                            .OrderBy(x => GetDayOrder(x.DayOfWeek))
                            .Select(x => TranslateDayOfWeek(x.DayOfWeek))
                            .Distinct()),
                        TimeText = BuildGroupedTimeText(scheduleRows.Where(x => x.Id == s.Id).ToList()),
                        ScheduleText = scheduleTextLookup.GetValueOrDefault(s.Id, s.GroupName),
                        RegisteredStudentCount = scheduleRegistrationCounts.GetValueOrDefault(s.Id)
                    })
                    .ToList();

                var students = registrationRows
                    .Where(r => r.CourseId == course.Id)
                    .GroupBy(r => new { r.StudentId, r.StudentCode, r.FullName })
                    .Select(g => new CreateClassStudentResponse
                    {
                        StudentId = g.Key.StudentId,
                        StudentCode = g.Key.StudentCode,
                        FullName = g.Key.FullName,
                        Status = g.Select(x => x.Status).FirstOrDefault() ?? "Chưa cập nhật",
                        RegisteredScheduleText = string.Join(", ", g.Select(x => x.ScheduleText).Distinct())
                    })
                    .OrderBy(x => x.FullName)
                    .ToList();

                return new CreateClassCourseResponse
                {
                    CourseId = course.Id,
                    CourseName = course.CourseName,
                    CourseCode = course.CourseCode,
                    MinStudents = course.MinStudents,
                    MaxStudents = course.MaxStudents,
                    Schedules = schedules,
                    RegisteredStudents = students
                };
            }).ToList();

            return new CreateClassViewModel
            {
                Request = request,
                CourseOptions = courseOptions,
                RoomOptions = roomOptions
            };
        }

        [HttpGet]
        public async Task<IActionResult> CreateClass()
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            var model = await BuildCreateClassViewModelAsync(excludeAssignedSchedules: true);
            return View(model);
        }
        [HttpPost]
        [AutoValidateAntiforgeryToken]
        public async Task<IActionResult> CreateClass(CreateClassRequest request)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            if (!request.CourseId.HasValue)
            {
                TempData["ToastMessage"] = "Vui lòng chọn khóa học.";
                TempData["ToastType"] = "error";
                return View(await BuildCreateClassViewModelAsync(request, excludeAssignedSchedules: true));
            }

            if (!request.RoomId.HasValue)
            {
                TempData["ToastMessage"] = "Vui lòng chọn phòng học.";
                TempData["ToastType"] = "error";
                return View(await BuildCreateClassViewModelAsync(request, excludeAssignedSchedules: true));
            }

            if (string.IsNullOrWhiteSpace(request.ClassName))
            {
                TempData["ToastMessage"] = "Vui lòng nhập tên lớp.";
                TempData["ToastType"] = "error";
                return View(await BuildCreateClassViewModelAsync(request, excludeAssignedSchedules: true));
            }

            if (!request.StartDate.HasValue)
            {
                TempData["ToastMessage"] = "Vui lòng chọn ngày bắt đầu.";
                TempData["ToastType"] = "error";
                return View(await BuildCreateClassViewModelAsync(request, excludeAssignedSchedules: true));
            }

            if (request.SelectedCourseScheduleIds == null || request.SelectedCourseScheduleIds.Count == 0)
            {
                TempData["ToastMessage"] = "Vui lòng chọn ít nhất một lịch học cho lớp.";
                TempData["ToastType"] = "error";
                return View(await BuildCreateClassViewModelAsync(request, excludeAssignedSchedules: true));
            }

            var selectedCourseScheduleIds = request.SelectedCourseScheduleIds
                .Distinct()
                .ToList();

            if (selectedCourseScheduleIds.Count != 1)
            {
                TempData["ToastMessage"] = "Mỗi lớp chỉ được tạo từ một lịch học đã phân công giáo viên.";
                TempData["ToastType"] = "error";
                return View(await BuildCreateClassViewModelAsync(request, excludeAssignedSchedules: true));
            }

            var className = request.ClassName.Trim();
            var ClassExist = await _context.Classes.AnyAsync(c => c.ClassName == className);
            if (ClassExist)
            {
                TempData["ToastMessage"] = "Lớp đã tồn tại.";
                TempData["ToastType"] = "error";
                return View(await BuildCreateClassViewModelAsync(request, excludeAssignedSchedules: true));
            }

            var selectedCourse = await _context.Courses
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == request.CourseId.Value);

            if (selectedCourse == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy khóa học.";
                TempData["ToastType"] = "error";
                return View(await BuildCreateClassViewModelAsync(request, excludeAssignedSchedules: true));
            }

            var selectedRoom = await _context.Rooms
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == request.RoomId.Value && r.Status);

            if (selectedRoom == null)
            {
                TempData["ToastMessage"] = "Phòng học đã chọn không hợp lệ.";
                TempData["ToastType"] = "error";
                return View(await BuildCreateClassViewModelAsync(request, excludeAssignedSchedules: true));
            }

            var selectedSchedules = await _context.CourseSchedules
                .AsNoTracking()
                .Where(cs => selectedCourseScheduleIds.Contains(cs.ScheduleGroupId))
                .ToListAsync();

            var selectedScheduleGroupIds = selectedSchedules
                .Select(cs => cs.ScheduleGroupId)
                .Distinct()
                .ToList();

            var validScheduleGroups = await _context.Set<CourseScheduleGroups>()
                .AsNoTracking()
                .Where(sg => sg.CourseId == request.CourseId.Value && selectedCourseScheduleIds.Contains(sg.Id))
                .ToListAsync();

            if (validScheduleGroups.Count != selectedCourseScheduleIds.Count ||
                selectedScheduleGroupIds.Count != validScheduleGroups.Count)
            {
                TempData["ToastMessage"] = "Có lịch học không thuộc khóa học đã chọn.";
                TempData["ToastType"] = "error";
                return View(await BuildCreateClassViewModelAsync(request, excludeAssignedSchedules: true));
            }

            if (validScheduleGroups.Any(sg => !sg.TeacherId.HasValue))
            {
                TempData["ToastMessage"] = "Có lịch học chưa phân công giáo viên. Vui lòng cập nhật giáo viên cho lịch trước khi tạo lớp.";
                TempData["ToastType"] = "error";
                return View(await BuildCreateClassViewModelAsync(request, excludeAssignedSchedules: true));
            }

            var selectedScheduleGroup = validScheduleGroups.First();
            var scheduleAlreadyAssigned = await _context.Classes
                .AsNoTracking()
                .AnyAsync(classes => classes.ScheduleGroupId == selectedScheduleGroup.Id &&
                                     classes.Status != "Completed" &&
                                     classes.Status != "Cancelled");

            if (scheduleAlreadyAssigned)
            {
                TempData["ToastMessage"] = "Lịch học này đã được tạo lớp.";
                TempData["ToastType"] = "error";
                return View(await BuildCreateClassViewModelAsync(request, excludeAssignedSchedules: true));
            }

            var registeredStudentIds = await GetRegisteredStudentIdsForScheduleAsync(selectedScheduleGroup.Id);
            if (registeredStudentIds.Count < selectedCourse.MinStudents)
            {
                TempData["ToastMessage"] = $"Lịch học này mới có {registeredStudentIds.Count} học viên đăng ký, chưa đủ tối thiểu {selectedCourse.MinStudents} học viên để tạo lớp.";
                TempData["ToastType"] = "error";
                return View(await BuildCreateClassViewModelAsync(request, excludeAssignedSchedules: true));
            }

            if (selectedCourse.MaxStudents > 0 && registeredStudentIds.Count > selectedCourse.MaxStudents)
            {
                TempData["ToastMessage"] = $"Số học viên đăng ký vượt quá sĩ số tối đa {selectedCourse.MaxStudents}.";
                TempData["ToastType"] = "error";
                return View(await BuildCreateClassViewModelAsync(request, excludeAssignedSchedules: true));
            }

            var teacherConflict = await FindTeacherClassScheduleConflictAsync(validScheduleGroups, selectedSchedules);
            if (teacherConflict != null)
            {
                TempData["ToastMessage"] = $"Giáo viên đã có lớp {teacherConflict.ClassName} trùng lịch {TranslateDayOfWeek(teacherConflict.DayOfWeek)} {teacherConflict.StartTime:HH\\:mm}-{teacherConflict.EndTime:HH\\:mm}.";
                TempData["ToastType"] = "error";
                return View(await BuildCreateClassViewModelAsync(request, excludeAssignedSchedules: true));
            }

            var roomConflict = await FindRoomScheduleConflictAsync(request.RoomId.Value, selectedSchedules);
            if (roomConflict != null)
            {
                TempData["ToastMessage"] = $"Phòng {selectedRoom.RoomName} đã có lớp {roomConflict.ClassName} trùng lịch {TranslateDayOfWeek(roomConflict.DayOfWeek)} {roomConflict.StartTime:HH\\:mm}-{roomConflict.EndTime:HH\\:mm}.";
                TempData["ToastType"] = "error";
                return View(await BuildCreateClassViewModelAsync(request, excludeAssignedSchedules: true));
            }

            var now = DateTime.Now;

            using var transaction = await _context.Database.BeginTransactionAsync();

            var classes = new Classes
            {
                CourseId = request.CourseId.Value,
                ScheduleGroupId = selectedScheduleGroup.Id,
                TeacherId = selectedScheduleGroup.TeacherId!.Value,
                RoomId = request.RoomId.Value,
                ClassName = className,
                StartDate = request.StartDate.Value,
                Status = "Planned",
                CreatedAt = now,
                UpdatedAt = now
            };

            _context.Classes.Add(classes);
            await _context.SaveChangesAsync();

            await AddRegisteredStudentsToClassAsync(classes.Id, selectedScheduleGroup.Id, registeredStudentIds, now);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["ToastMessage"] = "Tạo lớp thành công.";
            TempData["ToastType"] = "success";
            return RedirectToAction("Index");
        }

        [HttpGet]
        public async Task<IActionResult> DetailsClass(long? id)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            if (!id.HasValue || id.Value == 0)
            {
                TempData["ToastMessage"] = "Lớp học không hợp lệ.";
                TempData["ToastType"] = "error";
                return RedirectToAction("Index");
            }

            var classDetail = await _context.Classes
                .AsNoTracking()
                .Where(c => c.Id == id.Value)
                .Join(
                    _context.Courses.AsNoTracking(),
                    classes => classes.CourseId,
                    course => course.Id,
                    (classes, course) => new
                    {
                        Class = classes,
                        Course = course
                    })
                .Join(
                    _context.Rooms.AsNoTracking(),
                    item => item.Class.RoomId,
                    room => room.Id,
                    (item, room) => new ClassDetailResponse
                    {
                        Id = item.Class.Id,
                        CourseId = item.Class.CourseId,
                        ScheduleGroupId = item.Class.ScheduleGroupId,
                        TeacherId = item.Class.TeacherId,
                        RoomId = item.Class.RoomId,
                        ClassName = item.Class.ClassName,
                        StartDate = item.Class.StartDate,
                        Status = item.Class.Status,
                        CreatedAt = item.Class.CreatedAt,
                        UpdatedAt = item.Class.UpdatedAt,
                        CourseName = item.Course.CourseName,
                        CourseCode = item.Course.CourseCode,
                        CourseLevel = item.Course.Level,
                        CourseDuration = item.Course.Duration,
                        MinStudents = item.Course.MinStudents,
                        MaxStudents = item.Course.MaxStudents,
                        RoomName = room.RoomName,
                        RoomCode = room.RoomCode,
                        RoomLocation = room.Location,
                        RoomCapacity = room.Capacity,
                        RoomStatus = room.Status
                    })
                .FirstOrDefaultAsync();

            if (classDetail == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy lớp học.";
                TempData["ToastType"] = "error";
                return RedirectToAction("Index");
            }

            var classTeacherIds = await _context.Classes
                .AsNoTracking()
                .Where(c => c.Id == id.Value && c.TeacherId > 0)
                .Select(c => c.TeacherId)
                .ToListAsync();

            var scheduleTeacherIds = await _context.CourseScheduleGroups
                .AsNoTracking()
                .Where(sg => sg.Id == classDetail.ScheduleGroupId && sg.TeacherId.HasValue)
                .Select(sg => sg.TeacherId!.Value)
                .ToListAsync();

            var teacherIds = classTeacherIds
                .Concat(scheduleTeacherIds)
                .Where(t => t > 0)
                .Distinct()
                .ToList();

            var teachers = teacherIds.Count == 0
                ? new List<ClassDetailTeacherResponse>()
                : await _context.Teachers
                    .AsNoTracking()
                    .Include(t => t.User)
                    .Where(t => teacherIds.Contains(t.Id))
                    .Select(t => new ClassDetailTeacherResponse
                    {
                        TeacherId = t.Id,
                        TeacherName = t.User.FullName,
                        Email = t.User.Email,
                        Phone = t.User.Phone,
                        Specialization = t.Specialization ?? "",
                        Status = t.Status ?? ""
                    })
                    .OrderBy(t => t.TeacherName)
                    .ToListAsync();

            var students = await _context.Enrollments
                .AsNoTracking()
                .Where(e => e.ClassId == id.Value)
                .Join(
                    _context.Students.AsNoTracking().Include(s => s.User),
                    enrollment => enrollment.StudentId,
                    student => student.Id,
                    (enrollment, student) => new ClassDetailStudentResponse
                    {
                        StudentId = student.Id,
                        StudentCode = student.User.Username ?? ("HV" + student.Id.ToString("0000")),
                        StudentName = student.User.FullName,
                        Email = student.User.Email,
                        Phone = student.User.Phone,
                        Level = student.Level,
                        Status = enrollment.Status
                    })
                .OrderBy(s => s.StudentName)
                .ToListAsync();

            var schedules = classDetail.ScheduleGroupId > 0
                ? new List<long> { classDetail.ScheduleGroupId }
                : new List<long>();

            var scheduleGroupRows = schedules.Count == 0
                ? new List<CourseScheduleGroups>()
                : await _context.Set<CourseScheduleGroups>()
                    .AsNoTracking()
                    .Where(sg => schedules.Contains(sg.Id))
                    .ToListAsync();

            var courseScheduleRows = schedules.Count == 0
                ? new List<CourseSchedules>()
                : await _context.CourseSchedules
                    .AsNoTracking()
                    .Where(cs => schedules.Contains(cs.ScheduleGroupId))
                    .ToListAsync();

            var scheduleGroupTeacherIds = scheduleGroupRows
                .Where(sg => sg.TeacherId.HasValue)
                .Select(sg => sg.TeacherId!.Value)
                .Distinct()
                .ToList();
            var scheduleTeacherLookup = scheduleGroupTeacherIds.Count == 0
                ? new Dictionary<long, string>()
                : await _context.Teachers
                    .AsNoTracking()
                    .Include(t => t.User)
                    .Where(t => scheduleGroupTeacherIds.Contains(t.Id))
                    .ToDictionaryAsync(t => t.Id, t => t.User.FullName);

            var groupedSchedules = scheduleGroupRows
                .Select(group => new ClassDetailScheduleResponse
                {
                    CourseScheduleId = group.Id,
                    TeacherId = group.TeacherId,
                    TeacherName = group.TeacherId.HasValue
                        ? scheduleTeacherLookup.GetValueOrDefault(group.TeacherId.Value, "Chua cap nhat")
                        : "Chua phan cong",
                    DayOfWeek = string.Join(", ", courseScheduleRows
                        .Where(x => x.ScheduleGroupId == group.Id)
                        .OrderBy(x => GetDayOrder(x.DayOfWeek))
                        .Select(x => x.DayOfWeek)
                        .Distinct()),
                    ScheduleText = BuildGroupedScheduleText(group.GroupName, courseScheduleRows.Where(x => x.ScheduleGroupId == group.Id).ToList()),
                    TimeText = BuildGroupedTimeText(courseScheduleRows.Where(x => x.ScheduleGroupId == group.Id).ToList()),
                    StartTime = courseScheduleRows.Where(x => x.ScheduleGroupId == group.Id).OrderBy(x => x.StartTime).Select(x => x.StartTime).FirstOrDefault(),
                    EndTime = courseScheduleRows.Where(x => x.ScheduleGroupId == group.Id).OrderBy(x => x.StartTime).Select(x => x.EndTime).FirstOrDefault()
                })
                .OrderBy(s => s.StartTime)
                .ToList();

            var model = new ClassDetailViewModel
            {
                ClassDetail = classDetail,
                Teachers = teachers,
                Students = students,
                Schedules = groupedSchedules
            };

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> EditClass(long? id)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            if (!id.HasValue || id.Value == 0)
            {
                TempData["ToastMessage"] = "Lớp học không hợp lệ.";
                TempData["ToastType"] = "error";
                return RedirectToAction("Index");
            }

            var classId = id.Value;

            var existingClass = await _context.Classes
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == classId);

            if (existingClass == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy lớp học.";
                TempData["ToastType"] = "error";
                return RedirectToAction("Index");
            }

            var selectedCourseScheduleIds = existingClass.ScheduleGroupId > 0
                ? new List<long> { existingClass.ScheduleGroupId }
                : new List<long>();

            var request = new CreateClassRequest
            {
                ClassId = classId,
                CourseId = existingClass.CourseId,
                RoomId = existingClass.RoomId,
                ClassName = existingClass.ClassName,
                StartDate = existingClass.StartDate,
                SelectedCourseScheduleIds = selectedCourseScheduleIds
            };

            var model = await BuildCreateClassViewModelAsync(request);
            return View(model);
        }

        [HttpPost]
        [AutoValidateAntiforgeryToken]
        public async Task<IActionResult> EditClass(long id, CreateClassRequest request)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            if (id == 0)
            {
                TempData["ToastMessage"] = "Lớp học không hợp lệ.";
                TempData["ToastType"] = "error";
                return RedirectToAction("Index");
            }

            request.ClassId = id;

            if (!request.CourseId.HasValue)
            {
                TempData["ToastMessage"] = "Vui lòng chọn khóa học.";
                TempData["ToastType"] = "error";
                return View("EditClass", await BuildCreateClassViewModelAsync(request));
            }

            if (!request.RoomId.HasValue)
            {
                TempData["ToastMessage"] = "Vui lòng chọn phòng học.";
                TempData["ToastType"] = "error";
                return View("EditClass", await BuildCreateClassViewModelAsync(request));
            }

            if (string.IsNullOrWhiteSpace(request.ClassName))
            {
                TempData["ToastMessage"] = "Vui lòng nhập tên lớp.";
                TempData["ToastType"] = "error";
                return View("EditClass", await BuildCreateClassViewModelAsync(request));
            }

            if (!request.StartDate.HasValue)
            {
                TempData["ToastMessage"] = "Vui lòng chọn ngày bắt đầu.";
                TempData["ToastType"] = "error";
                return View("EditClass", await BuildCreateClassViewModelAsync(request));
            }

            if (request.SelectedCourseScheduleIds == null || request.SelectedCourseScheduleIds.Count == 0)
            {
                TempData["ToastMessage"] = "Vui lòng chọn ít nhất một lịch học cho lớp.";
                TempData["ToastType"] = "error";
                return View("EditClass", await BuildCreateClassViewModelAsync(request));
            }

            var existingClass = await _context.Classes
                .FirstOrDefaultAsync(c => c.Id == request.ClassId.Value);

            if (existingClass == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy lớp học.";
                TempData["ToastType"] = "error";
                return RedirectToAction("Index");
            }

            var className = request.ClassName.Trim();
            var duplicateClass = await _context.Classes
                .AnyAsync(c => c.Id != request.ClassId.Value && c.ClassName == className);

            if (duplicateClass)
            {
                TempData["ToastMessage"] = "Tên lớp đã tồn tại.";
                TempData["ToastType"] = "error";
                return View("EditClass", await BuildCreateClassViewModelAsync(request));
            }

            var selectedRoom = await _context.Rooms
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == request.RoomId.Value && r.Status);

            if (selectedRoom == null)
            {
                TempData["ToastMessage"] = "Phòng học đã chọn không hợp lệ.";
                TempData["ToastType"] = "error";
                return View("EditClass", await BuildCreateClassViewModelAsync(request));
            }

            var selectedCourse = await _context.Courses
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == request.CourseId.Value);

            if (selectedCourse == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy khóa học.";
                TempData["ToastType"] = "error";
                return View("EditClass", await BuildCreateClassViewModelAsync(request));
            }

            var selectedCourseScheduleIds = request.SelectedCourseScheduleIds
                .Distinct()
                .ToList();

            if (selectedCourseScheduleIds.Count != 1)
            {
                TempData["ToastMessage"] = "Mỗi lớp chỉ được gắn một lịch học đã phân công giáo viên.";
                TempData["ToastType"] = "error";
                return View("EditClass", await BuildCreateClassViewModelAsync(request));
            }

            var selectedSchedules = await _context.CourseSchedules
                .AsNoTracking()
                .Where(cs => selectedCourseScheduleIds.Contains(cs.ScheduleGroupId))
                .ToListAsync();

            var selectedScheduleGroupIds = selectedSchedules
                .Select(cs => cs.ScheduleGroupId)
                .Distinct()
                .ToList();

            var validScheduleGroups = await _context.Set<CourseScheduleGroups>()
                .AsNoTracking()
                .Where(sg => sg.CourseId == request.CourseId.Value && selectedCourseScheduleIds.Contains(sg.Id))
                .ToListAsync();

            if (validScheduleGroups.Count != selectedCourseScheduleIds.Count ||
                selectedScheduleGroupIds.Count != validScheduleGroups.Count)
            {
                TempData["ToastMessage"] = "Có lịch học không thuộc khóa học đã chọn.";
                TempData["ToastType"] = "error";
                return View("EditClass", await BuildCreateClassViewModelAsync(request));
            }

            if (validScheduleGroups.Any(sg => !sg.TeacherId.HasValue))
            {
                TempData["ToastMessage"] = "Có lịch học chưa phân công giáo viên. Vui lòng cập nhật giáo viên cho lịch trước khi sửa lớp.";
                TempData["ToastType"] = "error";
                return View("EditClass", await BuildCreateClassViewModelAsync(request));
            }

            var selectedScheduleGroup = validScheduleGroups.First();
            var scheduleAlreadyAssigned = await _context.Classes
                .AsNoTracking()
                .AnyAsync(classes => classes.Id != existingClass.Id &&
                                     classes.ScheduleGroupId == selectedScheduleGroup.Id &&
                                     classes.Status != "Completed" &&
                                     classes.Status != "Cancelled");

            if (scheduleAlreadyAssigned)
            {
                TempData["ToastMessage"] = "Lịch học này đã được gắn cho lớp khác.";
                TempData["ToastType"] = "error";
                return View("EditClass", await BuildCreateClassViewModelAsync(request));
            }

            var registeredStudentIds = await GetRegisteredStudentIdsForScheduleAsync(selectedScheduleGroup.Id);
            if (registeredStudentIds.Count < selectedCourse.MinStudents)
            {
                TempData["ToastMessage"] = $"Lịch học này mới có {registeredStudentIds.Count} học viên đăng ký, chưa đủ tối thiểu {selectedCourse.MinStudents} học viên để duy trì lớp.";
                TempData["ToastType"] = "error";
                return View("EditClass", await BuildCreateClassViewModelAsync(request));
            }

            var teacherConflict = await FindTeacherClassScheduleConflictAsync(validScheduleGroups, selectedSchedules, request.ClassId.Value);
            if (teacherConflict != null)
            {
                TempData["ToastMessage"] = $"Giáo viên đã có lớp {teacherConflict.ClassName} trùng lịch {TranslateDayOfWeek(teacherConflict.DayOfWeek)} {teacherConflict.StartTime:HH\\:mm}-{teacherConflict.EndTime:HH\\:mm}.";
                TempData["ToastType"] = "error";
                return View("EditClass", await BuildCreateClassViewModelAsync(request));
            }

            var roomConflict = await FindRoomScheduleConflictAsync(request.RoomId.Value, selectedSchedules, request.ClassId.Value);
            if (roomConflict != null)
            {
                TempData["ToastMessage"] = $"Phòng {selectedRoom.RoomName} đã có lớp {roomConflict.ClassName} trùng lịch {TranslateDayOfWeek(roomConflict.DayOfWeek)} {roomConflict.StartTime:HH\\:mm}-{roomConflict.EndTime:HH\\:mm}.";
                TempData["ToastType"] = "error";
                return View("EditClass", await BuildCreateClassViewModelAsync(request));
            }

            var now = DateTime.Now;

            using var transaction = await _context.Database.BeginTransactionAsync();

            existingClass.CourseId = request.CourseId.Value;
            existingClass.ScheduleGroupId = selectedScheduleGroup.Id;
            existingClass.TeacherId = selectedScheduleGroup.TeacherId!.Value;
            existingClass.RoomId = request.RoomId.Value;
            existingClass.ClassName = className;
            existingClass.StartDate = request.StartDate.Value;
            existingClass.UpdatedAt = now;

            await AddRegisteredStudentsToClassAsync(existingClass.Id, selectedScheduleGroup.Id, registeredStudentIds, now);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["ToastMessage"] = "Sửa lớp học thành công.";
            TempData["ToastType"] = "success";
            return RedirectToAction("Index");
        }

        [HttpGet]
        public async Task<IActionResult> AddTeacherToClass(long? ClassId)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            TempData["ToastMessage"] = "Giáo viên được phân công ở lịch học. Vui lòng cập nhật lịch của khóa hoặc sửa lịch đang gán cho lớp.";
            TempData["ToastType"] = "info";

            return ClassId.HasValue
                ? RedirectToAction(nameof(EditClass), new { id = ClassId.Value })
                : RedirectToAction(nameof(Index), "Schedule", new { area = "Admin" });
        }

        [HttpPost]
        [AutoValidateAntiforgeryToken]
        public IActionResult AddTeacherToClass(string? classId)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            TempData["ToastMessage"] = "Giáo viên được lấy theo lịch học đã phân công, không gán trực tiếp vào lớp.";
            TempData["ToastType"] = "info";
            return long.TryParse(classId, out var selectedClassId) && selectedClassId > 0
                ? RedirectToAction(nameof(EditClass), new { id = selectedClassId })
                : RedirectToAction(nameof(Index), "Schedule", new { area = "Admin" });
        }

        [HttpGet]
        public async Task<ActionResult> AddStudentToClass(long? classId, long? courseScheduleId)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            var classItemViews = await _context.Classes
                .AsNoTracking()
                .OrderBy(c => c.ClassName)
                .Select(c => new ClassItemViewModel
                {
                    Id = c.Id,
                    ClassName = c.ClassName
                })
                .ToListAsync();

            var selectedClass = classId.HasValue
                ? await _context.Classes
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.Id == classId.Value)
                : null;

            if (classId.HasValue && selectedClass == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy lớp học.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(AddStudentToClass));
            }

            var scheduleItemViews = new List<CourseScheduleOptionViewModel>();
            if (selectedClass != null)
            {
                var classScheduleGroupIds = selectedClass.ScheduleGroupId > 0
                    ? new List<long> { selectedClass.ScheduleGroupId }
                    : new List<long>();

                var scheduleGroups = classScheduleGroupIds.Count == 0
                    ? new List<CourseScheduleGroups>()
                    : await _context.Set<CourseScheduleGroups>()
                        .AsNoTracking()
                        .Where(sg => classScheduleGroupIds.Contains(sg.Id))
                        .ToListAsync();

                var scheduleRows = classScheduleGroupIds.Count == 0
                    ? new List<CourseSchedules>()
                    : await _context.CourseSchedules
                        .AsNoTracking()
                        .Where(cs => classScheduleGroupIds.Contains(cs.ScheduleGroupId))
                        .ToListAsync();

                var courseNameLookup = await _context.Courses
                    .AsNoTracking()
                    .Where(c => scheduleGroups.Select(sg => sg.CourseId).Contains(c.Id))
                    .ToDictionaryAsync(c => c.Id, c => c.CourseName);

                scheduleItemViews = scheduleGroups
                    .Select(group => new CourseScheduleOptionViewModel
                    {
                        Id = group.Id,
                        CourseId = group.CourseId,
                        CourseName = courseNameLookup.GetValueOrDefault(group.CourseId, "Chua cap nhat"),
                        ScheduleText = courseNameLookup.GetValueOrDefault(group.CourseId, "Chua cap nhat") + " - " +
                                       BuildGroupedScheduleText(group.GroupName, scheduleRows.Where(x => x.ScheduleGroupId == group.Id).ToList())
                    })
                    .OrderBy(x => x.CourseName)
                    .ThenBy(x => x.ScheduleText)
                    .ToList();
            }

            var selectedSchedule = scheduleItemViews.FirstOrDefault(x => x.Id == courseScheduleId);
            if (courseScheduleId.HasValue && selectedSchedule == null)
            {
                TempData["ToastMessage"] = "Lịch học không thuộc lớp đã chọn.";
                TempData["ToastType"] = "error";

                return RedirectToAction(nameof(AddStudentToClass), new { classId });
            }

            var enrolledStudentIds = classId.HasValue
                ? await _context.Enrollments
                    .AsNoTracking()
                    .Where(e => e.ClassId == classId.Value)
                    .Select(e => e.StudentId)
                    .ToListAsync()
                : new List<long>();

            var studentRegistrations = courseScheduleId.HasValue
                ? await _context.CourseRegistrations
                    .AsNoTracking()
                    .Where(cr => cr.CourseScheduleGroupId == courseScheduleId.Value &&
                                 cr.Status != "Cancelled" &&
                                 cr.Status != "Rejected")
                    .Join(
                        _context.Students.AsNoTracking().Include(s => s.User),
                        registration => registration.StudentId,
                        student => student.Id,
                        (registration, student) => new StudentRegistrationLookupItem
                        {
                            StudentId = student.Id,
                            StudentName = student.User.FullName,
                            Status = registration.Status
                        })
                    .ToListAsync()
                : new List<StudentRegistrationLookupItem>();

            var studentItemViews = studentRegistrations
                .GroupBy(x => x.StudentId)
                .Select(g => new StudentItemViewModel
                {
                    Id = g.Key,
                    StudentName = g.Select(x => x.StudentName).FirstOrDefault() ?? "Chưa cập nhật",
                    RegistrationSummary = "Trạng thái đăng ký: " + (g.Select(x => x.Status).FirstOrDefault() ?? "Chưa cập nhật"),
                    IsAlreadyInClass = enrolledStudentIds.Contains(g.Key)
                })
                .OrderBy(x => x.StudentName)
                .ToList();

            var model = new AddStudentClassViewModel
            {
                ScheduleItemViews = scheduleItemViews,
                ClassItemViews = classItemViews,
                StudentItemViews = studentItemViews,
                SelectedCourseScheduleId = courseScheduleId,
                SelectedCourseId = selectedSchedule?.CourseId ?? selectedClass?.CourseId,
                SelectedClassId = classId
            };

            return View(model);
        }

        [HttpPost]
        [AutoValidateAntiforgeryToken]
        public async Task<IActionResult> AddStudentToClass(CourseRequest request)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            if (!request.ClassId.HasValue)
            {
                TempData["ToastMessage"] = "Vui lòng chọn lớp.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(AddStudentToClass));
            }

            if (!request.CourseScheduleId.HasValue)
            {
                TempData["ToastMessage"] = "Vui lòng chọn lịch học của lớp.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(AddStudentToClass), new { classId = request.ClassId });
            }

            if (request.StudentIds == null || request.StudentIds.Count == 0)
            {
                TempData["ToastMessage"] = "Vui lòng chọn ít nhất một học viên.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(AddStudentToClass), new { classId = request.ClassId, courseScheduleId = request.CourseScheduleId });
            }

            var selectedClass = await _context.Classes
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == request.ClassId.Value);

            if (selectedClass == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy lớp học.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(AddStudentToClass));
            }

            if (selectedClass.ScheduleGroupId != request.CourseScheduleId.Value)
            {
                TempData["ToastMessage"] = "Lịch học không thuộc lớp đã chọn.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(AddStudentToClass), new { classId = request.ClassId });
            }

            var validStudentIds = await _context.CourseRegistrations
                .AsNoTracking()
                .Where(cr => cr.CourseScheduleGroupId == request.CourseScheduleId.Value &&
                             request.StudentIds.Contains(cr.StudentId) &&
                             cr.Status != "Cancelled" &&
                             cr.Status != "Rejected")
                .Select(cr => cr.StudentId)
                .Distinct()
                .ToListAsync();

            if (validStudentIds.Count == 0)
            {
                TempData["ToastMessage"] = "Không có học viên hợp lệ cho lịch học này.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(AddStudentToClass), new { classId = request.ClassId, courseScheduleId = request.CourseScheduleId });
            }

            var existingStudentIds = await _context.Enrollments
                .AsNoTracking()
                .Where(e => e.ClassId == request.ClassId.Value && validStudentIds.Contains(e.StudentId))
                .Select(e => e.StudentId)
                .ToListAsync();

            var newEnrollments = validStudentIds
                .Except(existingStudentIds)
                .Select(studentId => new Enrollments
                {
                    StudentId = studentId,
                    ClassId = request.ClassId.Value,
                    Status = "Active",
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                })
                .ToList();

            if (newEnrollments.Count == 0)
            {
                TempData["ToastMessage"] = "Các học viên đã có trong lớp này.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(AddStudentToClass), new { classId = request.ClassId, courseScheduleId = request.CourseScheduleId });
            }

            _context.Enrollments.AddRange(newEnrollments);

            var registrations = await _context.CourseRegistrations
                .Where(cr => cr.CourseScheduleGroupId == request.CourseScheduleId.Value &&
                             validStudentIds.Contains(cr.StudentId) &&
                             cr.Status != "Cancelled" &&
                             cr.Status != "Rejected")
                .ToListAsync();

            foreach (var registration in registrations)
            {
                registration.Status = "Approved";
            }

            await _context.SaveChangesAsync();

            TempData["ToastMessage"] = $"Đã thêm {newEnrollments.Count} học viên vào lớp.";
            TempData["ToastType"] = "success";
            return RedirectToAction(nameof(AddStudentToClass), new { classId = request.ClassId, courseScheduleId = request.CourseScheduleId });
        }

        [HttpGet]
        public async Task<IActionResult> TransferStudentClass(long? sourceClassId, long? targetClassId)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            var request = new TransferClassRequest
            {
                SourceClassId = sourceClassId,
                TargetClassId = targetClassId
            };

            var model = await BuildTransferClassViewModelAsync(request);
            return View(model);
        }

        [HttpPost]
        [AutoValidateAntiforgeryToken]
        public async Task<IActionResult> TransferStudentClass(TransferClassRequest request)
        {
            var role = HttpContext.Session.GetString("AdminRole");
            if (role != "Admin")
            {
                return RedirectToAction("Index", "Login");
            }

            if (!request.SourceClassId.HasValue)
            {
                TempData["ToastMessage"] = "Vui lòng chọn lớp nguồn.";
                TempData["ToastType"] = "error";
                return View(await BuildTransferClassViewModelAsync(request));
            }

            if (!request.TargetClassId.HasValue)
            {
                TempData["ToastMessage"] = "Vui lòng chọn lớp đích.";
                TempData["ToastType"] = "error";
                return View(await BuildTransferClassViewModelAsync(request));
            }

            if (request.SourceClassId.Value == request.TargetClassId.Value)
            {
                TempData["ToastMessage"] = "Lớp nguồn và lớp đích không được trùng nhau.";
                TempData["ToastType"] = "error";
                return View(await BuildTransferClassViewModelAsync(request));
            }

            if (request.StudentIds == null || request.StudentIds.Count == 0)
            {
                TempData["ToastMessage"] = "Vui lòng chọn ít nhất một học viên.";
                TempData["ToastType"] = "error";
                return View(await BuildTransferClassViewModelAsync(request));
            }

            var sourceClass = await _context.Classes
                .FirstOrDefaultAsync(c => c.Id == request.SourceClassId.Value);

            if (sourceClass == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy lớp nguồn.";
                TempData["ToastType"] = "error";
                return RedirectToAction(nameof(TransferStudentClass));
            }

            var targetClass = await _context.Classes
                .FirstOrDefaultAsync(c => c.Id == request.TargetClassId.Value);

            if (targetClass == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy lớp đích.";
                TempData["ToastType"] = "error";
                return View(await BuildTransferClassViewModelAsync(request));
            }

            if (sourceClass.CourseId != targetClass.CourseId)
            {
                TempData["ToastMessage"] = "Chỉ có thể chuyển học viên giữa các lớp cùng khóa học.";
                TempData["ToastType"] = "error";
                return View(await BuildTransferClassViewModelAsync(request));
            }

            var enrollments = await _context.Enrollments
                .Where(e => e.ClassId == request.SourceClassId.Value && request.StudentIds.Contains(e.StudentId))
                .ToListAsync();

            if (enrollments.Count == 0)
            {
                TempData["ToastMessage"] = "Không có học viên hợp lệ trong lớp nguồn.";
                TempData["ToastType"] = "error";
                return View(await BuildTransferClassViewModelAsync(request));
            }

            var duplicatedStudentIds = await _context.Enrollments
                .AsNoTracking()
                .Where(e => e.ClassId == request.TargetClassId.Value && request.StudentIds.Contains(e.StudentId))
                .Select(e => e.StudentId)
                .Distinct()
                .ToListAsync();

            if (duplicatedStudentIds.Count > 0)
            {
                TempData["ToastMessage"] = "Có học viên đã tồn tại trong lớp đích.";
                TempData["ToastType"] = "error";
                return View(await BuildTransferClassViewModelAsync(request));
            }

            var targetCourse = await _context.Courses
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == targetClass.CourseId);

            if (targetCourse == null)
            {
                TempData["ToastMessage"] = "Không tìm thấy khóa học của lớp đích.";
                TempData["ToastType"] = "error";
                return View(await BuildTransferClassViewModelAsync(request));
            }

            var targetStudentCount = await _context.Enrollments
                .AsNoTracking()
                .Where(e => e.ClassId == request.TargetClassId.Value)
                .Select(e => e.StudentId)
                .Distinct()
                .CountAsync();

            var studentIdsToTransfer = enrollments
                .Select(e => e.StudentId)
                .Distinct()
                .ToList();

            var transferCount = studentIdsToTransfer.Count;

            if (targetCourse.MaxStudents > 0 && targetStudentCount + transferCount > targetCourse.MaxStudents)
            {
                TempData["ToastMessage"] = "Lớp đích không đủ chỗ cho số học viên được chọn.";
                TempData["ToastType"] = "error";
                return View(await BuildTransferClassViewModelAsync(request));
            }

            var targetScheduleGroupIds = targetClass.ScheduleGroupId > 0
                ? new List<long> { targetClass.ScheduleGroupId }
                : new List<long>();

            if (targetScheduleGroupIds.Count == 0)
            {
                TempData["ToastMessage"] = "Lớp đích chưa có lịch học để nhận học viên.";
                TempData["ToastType"] = "error";
                return View(await BuildTransferClassViewModelAsync(request));
            }

            if (targetScheduleGroupIds.Count > 1)
            {
                TempData["ToastMessage"] = "Lớp đích có nhiều lịch học, hệ thống chưa xác định được lịch cần chuyển cho học viên.";
                TempData["ToastType"] = "error";
                return View(await BuildTransferClassViewModelAsync(request));
            }

            var targetScheduleGroupId = targetScheduleGroupIds[0];

            var courseScheduleGroupIds = await _context.CourseScheduleGroups
                .AsNoTracking()
                .Where(sg => sg.CourseId == targetClass.CourseId)
                .Select(sg => sg.Id)
                .ToListAsync();

            var existingTargetStudentIds = await _context.CourseRegistrations
                .AsNoTracking()
                .Where(cr => cr.CourseScheduleGroupId == targetScheduleGroupId &&
                             studentIdsToTransfer.Contains(cr.StudentId))
                .Select(cr => cr.StudentId)
                .Distinct()
                .ToListAsync();

            var targetRegistrationCount = await _context.CourseRegistrations
                .AsNoTracking()
                .Where(cr => cr.CourseScheduleGroupId == targetScheduleGroupId)
                .Select(cr => cr.StudentId)
                .Distinct()
                .CountAsync();

            var additionalRegistrationCount = studentIdsToTransfer
                .Except(existingTargetStudentIds)
                .Count();

            if (targetCourse.MaxStudents > 0 &&
                targetRegistrationCount + additionalRegistrationCount > targetCourse.MaxStudents)
            {
                TempData["ToastMessage"] = "Lịch học của lớp đích không đủ chỗ cho số học viên được chọn.";
                TempData["ToastType"] = "error";
                return View(await BuildTransferClassViewModelAsync(request));
            }

            var courseRegistrations = courseScheduleGroupIds.Count == 0
                ? new List<TransferCourseRegistrationRow>()
                : await _context.CourseRegistrations
                    .AsNoTracking()
                    .Where(cr => courseScheduleGroupIds.Contains(cr.CourseScheduleGroupId) &&
                                 studentIdsToTransfer.Contains(cr.StudentId) &&
                                 cr.Status != "Cancelled" &&
                                 cr.Status != "Rejected")
                    .Select(cr => new TransferCourseRegistrationRow
                    {
                        Id = cr.Id,
                        StudentId = cr.StudentId,
                        CourseScheduleGroupId = cr.CourseScheduleGroupId
                    })
                    .ToListAsync();

            var now = DateTime.Now;
            var registrationIdsToMove = new HashSet<long>();
            var registrationIdsToDelete = new HashSet<long>();
            var registrationsToCreate = new List<CourseRegistrations>();

            foreach (var studentId in studentIdsToTransfer)
            {
                var studentRegistrations = courseRegistrations
                    .Where(cr => cr.StudentId == studentId)
                    .OrderByDescending(cr => cr.CourseScheduleGroupId == targetScheduleGroupId)
                    .ToList();

                var targetRegistration = studentRegistrations
                    .FirstOrDefault(cr => cr.CourseScheduleGroupId == targetScheduleGroupId);

                if (targetRegistration == null)
                {
                    targetRegistration = studentRegistrations.FirstOrDefault();

                    if (targetRegistration == null)
                    {
                        registrationsToCreate.Add(new CourseRegistrations
                        {
                            StudentId = studentId,
                            CourseScheduleGroupId = targetScheduleGroupId,
                            Status = "Approved",
                            RegisteredAt = now
                        });
                    }
                    else
                    {
                        registrationIdsToMove.Add(targetRegistration.Id);
                        targetRegistration.CourseScheduleGroupId = targetScheduleGroupId;
                    }
                }

                foreach (var duplicateRegistration in studentRegistrations.Where(cr => targetRegistration == null || cr.Id != targetRegistration.Id))
                {
                    registrationIdsToDelete.Add(duplicateRegistration.Id);
                }
            }

            foreach (var registrationId in registrationIdsToMove)
            {
                var registrationToMove = new CourseRegistrations
                {
                    Id = registrationId,
                    CourseScheduleGroupId = targetScheduleGroupId,
                    Status = "Approved"
                };

                _context.CourseRegistrations.Attach(registrationToMove);
                _context.Entry(registrationToMove)
                    .Property(cr => cr.CourseScheduleGroupId)
                    .IsModified = true;
                _context.Entry(registrationToMove)
                    .Property(cr => cr.Status)
                    .IsModified = true;
            }

            foreach (var registrationId in registrationIdsToDelete)
            {
                _context.CourseRegistrations.Remove(new CourseRegistrations
                {
                    Id = registrationId
                });
            }

            if (registrationsToCreate.Count > 0)
            {
                _context.CourseRegistrations.AddRange(registrationsToCreate);
            }

            foreach (var enrollment in enrollments)
            {
                enrollment.ClassId = request.TargetClassId.Value;
                enrollment.UpdatedAt = now;
            }

            await _context.SaveChangesAsync();

            TempData["ToastMessage"] = $"Đã chuyển {transferCount} học viên sang lớp mới.";
            TempData["ToastType"] = "success";
            return RedirectToAction(nameof(TransferStudentClass), new
            {
                sourceClassId = request.SourceClassId,
                targetClassId = request.TargetClassId
            });
        }

        private async Task<TransferClassViewModel> BuildTransferClassViewModelAsync(TransferClassRequest? request = null)
        {
            request ??= new TransferClassRequest();

            var classRows = await _context.Classes
                .AsNoTracking()
                .Join(
                    _context.Courses.AsNoTracking(),
                    classes => classes.CourseId,
                    course => course.Id,
                    (classes, course) => new
                    {
                        ClassId = classes.Id,
                        classes.CourseId,
                        classes.TeacherId,
                        classes.ScheduleGroupId,
                        classes.ClassName,
                        CourseName = course.CourseName,
                        course.MaxStudents
                    })
                .OrderBy(x => x.ClassName)
                .ToListAsync();

            var classIds = classRows.Select(x => x.ClassId).ToList();

            var teacherIds = classRows
                .Where(x => x.TeacherId > 0)
                .Select(x => x.TeacherId)
                .Distinct()
                .ToList();

            var teacherNameLookup = teacherIds.Count == 0
                ? new Dictionary<long, string>()
                : await _context.Teachers
                    .AsNoTracking()
                    .Include(t => t.User)
                    .Where(t => teacherIds.Contains(t.Id))
                    .ToDictionaryAsync(t => t.Id, t => t.User.FullName);

            var teacherLookup = classRows.ToDictionary(
                x => x.ClassId,
                x => x.TeacherId > 0
                    ? teacherNameLookup.GetValueOrDefault(x.TeacherId, "Chưa cập nhật")
                    : "Chưa phân công");

            var studentCountLookup = classIds.Count == 0
                ? new Dictionary<long, int>()
                : await _context.Enrollments
                    .AsNoTracking()
                    .Where(e => classIds.Contains(e.ClassId))
                    .GroupBy(e => e.ClassId)
                    .Select(g => new
                    {
                        ClassId = g.Key,
                        Count = g.Select(x => x.StudentId).Distinct().Count()
                    })
                    .ToDictionaryAsync(x => x.ClassId, x => x.Count);

            var scheduleRows = classIds.Count == 0
                ? new List<TransferClassScheduleLookupRow>()
                : await _context.Classes
                    .AsNoTracking()
                    .Where(cs => classIds.Contains(cs.Id))
                    .Join(
                        _context.CourseSchedules.AsNoTracking(),
                        classes => classes.ScheduleGroupId,
                        courseSchedule => courseSchedule.ScheduleGroupId,
                        (classes, courseSchedule) => new TransferClassScheduleLookupRow
                        {
                            ClassId = classes.Id,
                            DayOfWeek = courseSchedule.DayOfWeek,
                            StartTime = courseSchedule.StartTime
                        })
                    .ToListAsync();

            var scheduleLookup = scheduleRows
                .GroupBy(x => x.ClassId)
                .ToDictionary(
                    g => g.Key,
                    g =>
                    {
                        var orderedSchedules = g
                            .OrderBy(x => GetDayOrder(x.DayOfWeek))
                            .ThenBy(x => x.StartTime)
                            .ToList();

                        if (orderedSchedules.Count == 0)
                        {
                            return "Chưa xếp lịch";
                        }

                        var days = orderedSchedules
                            .Select(x => TranslateDayOfWeek(x.DayOfWeek))
                            .Distinct()
                            .ToList();

                        return string.Join(", ", days) + " • " + orderedSchedules.First().StartTime.ToString("HH:mm");
                    });

            var sourceClasses = classRows
                .Select(x => new TransferClassResponse
                {
                    ClassId = x.ClassId,
                    CourseId = x.CourseId,
                    ClassName = x.ClassName,
                    CourseName = x.CourseName,
                    TeacherName = teacherLookup.GetValueOrDefault(x.ClassId, "Chưa phân công"),
                    ScheduleSummary = scheduleLookup.GetValueOrDefault(x.ClassId, "Chưa xếp lịch"),
                    CurrentStudentCount = studentCountLookup.GetValueOrDefault(x.ClassId),
                    MaxStudents = x.MaxStudents
                })
                .ToList();

            var selectedSourceClass = request.SourceClassId.HasValue
                ? sourceClasses.FirstOrDefault(x => x.ClassId == request.SourceClassId.Value)
                : null;

            var targetClasses = selectedSourceClass == null
                ? new List<TransferClassResponse>()
                : sourceClasses
                    .Where(x => x.CourseId == selectedSourceClass.CourseId && x.ClassId != selectedSourceClass.ClassId)
                    .OrderBy(x => x.ClassName)
                    .ToList();

            if (request.TargetClassId.HasValue && !targetClasses.Any(x => x.ClassId == request.TargetClassId.Value))
            {
                request.TargetClassId = null;
            }

            var students = !request.SourceClassId.HasValue
                ? new List<TransferStudentResponse>()
                : await _context.Enrollments
                    .AsNoTracking()
                    .Where(e => e.ClassId == request.SourceClassId.Value)
                    .Join(
                        _context.Students.AsNoTracking().Include(s => s.User),
                        enrollment => enrollment.StudentId,
                        student => student.Id,
                        (enrollment, student) => new TransferStudentResponse
                        {
                            StudentId = student.Id,
                            StudentName = student.User.FullName,
                            Status = enrollment.Status
                        })
                    .OrderBy(x => x.StudentName)
                    .ToListAsync();

            return new TransferClassViewModel
            {
                Request = request,
                SourceClasses = sourceClasses,
                TargetClasses = targetClasses,
                Students = students
            };
        }

        private async Task<List<long>> GetRegisteredStudentIdsForScheduleAsync(long scheduleGroupId)
        {
            return await _context.CourseRegistrations
                .AsNoTracking()
                .Where(cr => cr.CourseScheduleGroupId == scheduleGroupId &&
                             cr.Status != "Rejected" &&
                             cr.Status != "Cancelled")
                .Select(cr => cr.StudentId)
                .Distinct()
                .ToListAsync();
        }

        private async Task<RoomScheduleConflictRow?> FindRoomScheduleConflictAsync(
            long roomId,
            List<CourseSchedules> selectedSchedules,
            long? excludeClassId = null)
        {
            if (selectedSchedules.Count == 0)
            {
                return null;
            }

            var existingRows = await _context.Classes
                .AsNoTracking()
                .Where(classes => classes.RoomId == roomId &&
                                  (!excludeClassId.HasValue || classes.Id != excludeClassId.Value) &&
                                  classes.Status != "Completed" &&
                                  classes.Status != "Cancelled")
                .Join(
                    _context.CourseSchedules.AsNoTracking(),
                    classes => classes.ScheduleGroupId,
                    courseSchedule => courseSchedule.ScheduleGroupId,
                    (classes, courseSchedule) => new RoomScheduleConflictRow
                    {
                        ClassId = classes.Id,
                        ClassName = classes.ClassName,
                        ScheduleGroupId = classes.ScheduleGroupId,
                        DayOfWeek = courseSchedule.DayOfWeek,
                        StartTime = courseSchedule.StartTime,
                        EndTime = courseSchedule.EndTime
                    })
                .ToListAsync();

            existingRows = existingRows
                .GroupBy(t => new { t.ClassId, t.ScheduleGroupId, t.DayOfWeek, t.StartTime, t.EndTime })
                .Select(t => t.First())
                .ToList();

            return existingRows.FirstOrDefault(existingRow =>
                selectedSchedules.Any(selectedRow =>
                    NormalizeDayOfWeek(selectedRow.DayOfWeek) == NormalizeDayOfWeek(existingRow.DayOfWeek) &&
                    selectedRow.StartTime < existingRow.EndTime &&
                    selectedRow.EndTime > existingRow.StartTime));
        }

        private async Task AddRegisteredStudentsToClassAsync(long classId, long scheduleGroupId, List<long> registeredStudentIds, DateTime now)
        {
            if (registeredStudentIds.Count == 0)
            {
                return;
            }

            var existingStudentIds = await _context.Enrollments
                .AsNoTracking()
                .Where(e => e.ClassId == classId && registeredStudentIds.Contains(e.StudentId))
                .Select(e => e.StudentId)
                .ToListAsync();

            var newEnrollments = registeredStudentIds
                .Except(existingStudentIds)
                .Select(studentId => new Enrollments
                {
                    StudentId = studentId,
                    ClassId = classId,
                    Status = "Active",
                    CreatedAt = now,
                    UpdatedAt = now
                })
                .ToList();

            if (newEnrollments.Count > 0)
            {
                _context.Enrollments.AddRange(newEnrollments);
            }

            var registrations = await _context.CourseRegistrations
                .Where(cr => cr.CourseScheduleGroupId == scheduleGroupId &&
                             registeredStudentIds.Contains(cr.StudentId) &&
                             cr.Status != "Rejected" &&
                             cr.Status != "Cancelled")
                .ToListAsync();

            foreach (var registration in registrations)
            {
                registration.Status = "Approved";
            }

            var students = await _context.Students
                .Where(s => registeredStudentIds.Contains(s.Id))
                .ToListAsync();

            foreach (var student in students)
            {
                if (student.Status != "Active")
                {
                    student.Status = "Active";
                    student.UpdatedAt = now;
                }
            }
        }

        private async Task<TeacherScheduleConflictRow?> FindTeacherClassScheduleConflictAsync(
            List<CourseScheduleGroups> scheduleGroups,
            List<CourseSchedules> selectedSchedules,
            long? excludeClassId = null)
        {
            foreach (var scheduleGroup in scheduleGroups.Where(sg => sg.TeacherId.HasValue))
            {
                var rows = selectedSchedules
                    .Where(cs => cs.ScheduleGroupId == scheduleGroup.Id)
                    .ToList();

                var conflict = await FindTeacherClassScheduleConflictAsync(
                    scheduleGroup.TeacherId!.Value,
                    rows,
                    excludeClassId);

                if (conflict != null)
                {
                    return conflict;
                }
            }

            return null;
        }

        private async Task<TeacherScheduleConflictRow?> FindTeacherClassScheduleConflictAsync(
            long teacherId,
            List<CourseSchedules> selectedSchedules,
            long? excludeClassId = null)
        {
            if (selectedSchedules.Count == 0)
            {
                return null;
            }

            var existingRows = await _context.Classes
                .AsNoTracking()
                .Where(classes => classes.TeacherId == teacherId &&
                                  (!excludeClassId.HasValue || classes.Id != excludeClassId.Value) &&
                                  classes.Status != "Completed" &&
                                  classes.Status != "Cancelled")
                .Join(
                    _context.CourseSchedules.AsNoTracking(),
                    classes => classes.ScheduleGroupId,
                    courseSchedule => courseSchedule.ScheduleGroupId,
                    (classes, courseSchedule) => new TeacherScheduleConflictRow
                    {
                        ClassId = classes.Id,
                        ClassName = classes.ClassName,
                        ScheduleGroupId = classes.ScheduleGroupId,
                        DayOfWeek = courseSchedule.DayOfWeek,
                        StartTime = courseSchedule.StartTime,
                        EndTime = courseSchedule.EndTime
                    })
                .ToListAsync();

            existingRows = existingRows
                .GroupBy(t => new { t.ClassId, t.ScheduleGroupId, t.DayOfWeek, t.StartTime, t.EndTime })
                .Select(t => t.First())
                .ToList();

            return existingRows.FirstOrDefault(existingRow =>
                selectedSchedules.Any(selectedRow =>
                    NormalizeDayOfWeek(selectedRow.DayOfWeek) == NormalizeDayOfWeek(existingRow.DayOfWeek) &&
                    selectedRow.StartTime < existingRow.EndTime &&
                    selectedRow.EndTime > existingRow.StartTime));
        }

        private static string FormatScheduleText(string dayOfWeek, TimeOnly startTime, TimeOnly endTime)
        {
            return TranslateDayOfWeek(dayOfWeek) + " - " + startTime.ToString("HH:mm") + " đến " + endTime.ToString("HH:mm");
        }

        private static string BuildGroupedScheduleText(string? groupName, List<CreateClassScheduleLookupRow> rows)
        {
            if (rows == null || rows.Count == 0)
            {
                return string.IsNullOrWhiteSpace(groupName) ? "Chưa xếp lịch" : groupName!;
            }

            var orderedRows = rows
                .OrderBy(x => GetDayOrder(x.DayOfWeek))
                .ThenBy(x => x.StartTime)
                .ToList();

            var compactDays = string.Join("-", orderedRows
                .Select(x => GetShortDayLabel(x.DayOfWeek))
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct());

            var timeText = orderedRows.First().StartTime.ToString("HH:mm") + "-" + orderedRows.First().EndTime.ToString("HH:mm");
            var patternText = string.IsNullOrWhiteSpace(compactDays) ? timeText : compactDays + ", " + timeText;

            return string.IsNullOrWhiteSpace(groupName)
                ? patternText
                : groupName + " - " + patternText;
        }

        private static string BuildGroupedScheduleText(string? groupName, List<CourseSchedules> rows)
        {
            var convertedRows = rows
                .Select(x => new CreateClassScheduleLookupRow
                {
                    Id = x.ScheduleGroupId,
                    DayOfWeek = x.DayOfWeek,
                    StartTime = x.StartTime,
                    EndTime = x.EndTime
                })
                .ToList();

            return BuildGroupedScheduleText(groupName, convertedRows);
        }

        private static string BuildGroupedTimeText(List<CreateClassScheduleLookupRow> rows)
        {
            if (rows == null || rows.Count == 0)
            {
                return "Chưa cập nhật";
            }

            var firstRow = rows
                .OrderBy(x => x.StartTime)
                .First();

            return firstRow.StartTime.ToString("HH:mm") + " - " + firstRow.EndTime.ToString("HH:mm");
        }

        private static string BuildGroupedTimeText(List<CourseSchedules> rows)
        {
            var convertedRows = rows
                .Select(x => new CreateClassScheduleLookupRow
                {
                    Id = x.ScheduleGroupId,
                    DayOfWeek = x.DayOfWeek,
                    StartTime = x.StartTime,
                    EndTime = x.EndTime
                })
                .ToList();

            return BuildGroupedTimeText(convertedRows);
        }

        private static string GetShortDayLabel(string dayOfWeek)
        {
            return dayOfWeek switch
            {
                "Monday" => "T2",
                "Tuesday" => "T3",
                "Wednesday" => "T4",
                "Thursday" => "T5",
                "Friday" => "T6",
                "Saturday" => "T7",
                "Sunday" => "CN",
                _ => dayOfWeek
            };
        }

        private static int GetDayOrder(string dayOfWeek)
        {
            return dayOfWeek switch
            {
                "Monday" => 1,
                "Tuesday" => 2,
                "Wednesday" => 3,
                "Thursday" => 4,
                "Friday" => 5,
                "Saturday" => 6,
                "Sunday" => 7,
                _ => 99
            };
        }

        private static string NormalizeDayOfWeek(string? dayOfWeek)
        {
            return (dayOfWeek ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "monday" or "thứ hai" or "thứ 2" or "thu 2" => "Monday",
                "tuesday" or "thứ ba" or "thứ 3" or "thu 3" => "Tuesday",
                "wednesday" or "thứ tư" or "thứ 4" or "thu 4" => "Wednesday",
                "thursday" or "thứ năm" or "thứ 5" or "thu 5" => "Thursday",
                "friday" or "thứ sáu" or "thứ 6" or "thu 6" => "Friday",
                "saturday" or "thứ bảy" or "thứ 7" or "thu 7" => "Saturday",
                "sunday" or "chủ nhật" or "chu nhat" => "Sunday",
                _ => string.Empty
            };
        }

        private static string TranslateDayOfWeek(string dayOfWeek)
        {
            return dayOfWeek switch
            {
                "Monday" => "Thứ hai",
                "Tuesday" => "Thứ ba",
                "Wednesday" => "Thứ tư",
                "Thursday" => "Thứ năm",
                "Friday" => "Thứ sáu",
                "Saturday" => "Thứ bảy",
                "Sunday" => "Chủ nhật",
                _ => dayOfWeek
            };
        }

        private sealed class CreateClassScheduleLookupRow
        {
            public long Id { get; set; }
            public string DayOfWeek { get; set; } = "";
            public TimeOnly StartTime { get; set; }
            public TimeOnly EndTime { get; set; }
        }

        private sealed class CreateClassRegistrationLookupRow
        {
            public long CourseId { get; set; }
            public long ScheduleGroupId { get; set; }
            public long StudentId { get; set; }
            public string StudentCode { get; set; } = "";
            public string FullName { get; set; } = "";
            public string Status { get; set; } = "";
            public string ScheduleText { get; set; } = "";
        }

        private sealed class TransferClassScheduleLookupRow
        {
            public long ClassId { get; set; }
            public string DayOfWeek { get; set; } = "";
            public TimeOnly StartTime { get; set; }
        }

        private sealed class TransferCourseRegistrationRow
        {
            public long Id { get; set; }
            public long StudentId { get; set; }
            public long CourseScheduleGroupId { get; set; }
        }

        private sealed class TeacherScheduleConflictRow
        {
            public long ClassId { get; set; }
            public string ClassName { get; set; } = "";
            public long ScheduleGroupId { get; set; }
            public string DayOfWeek { get; set; } = "";
            public TimeOnly StartTime { get; set; }
            public TimeOnly EndTime { get; set; }
        }

        private sealed class RoomScheduleConflictRow
        {
            public long ClassId { get; set; }
            public string ClassName { get; set; } = "";
            public long ScheduleGroupId { get; set; }
            public string DayOfWeek { get; set; } = "";
            public TimeOnly StartTime { get; set; }
            public TimeOnly EndTime { get; set; }
        }

    }
}
