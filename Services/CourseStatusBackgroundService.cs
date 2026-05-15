using Microsoft.EntityFrameworkCore;
using TTTA.Models;

namespace TTTA.Services
{
    public class CourseStatusBackgroundService : BackgroundService
    {
        private const string CourseStatusClosedRegistration = "ClosedRegistration";
        private readonly IServiceScopeFactory _serviceScopeFactory;

        public CourseStatusBackgroundService(IServiceScopeFactory serviceScopeFactory)
        {
            _serviceScopeFactory = serviceScopeFactory;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await UpdateCourseStatusesByEndDateAsync(stoppingToken);
                await Task.Delay(TimeSpan.FromMinutes(30), stoppingToken);
            }
        }

        private async Task UpdateCourseStatusesByEndDateAsync(CancellationToken stoppingToken)
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<DataContext>();

            var courses = await context.Courses
                .Where(t =>
                    t.EndDate.HasValue &&
                    t.EndDate.Value.Date < DateTime.Today &&
                    t.Status != CourseStatusClosedRegistration)
                .ToListAsync(stoppingToken);

            if (courses.Count == 0)
            {
                return;
            }

            foreach (var course in courses)
            {
                course.Status = CourseStatusClosedRegistration;
                course.UpdatedAt = DateTime.Now;
            }

            await context.SaveChangesAsync(stoppingToken);
        }
    }
}
