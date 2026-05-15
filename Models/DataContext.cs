using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using TTTA.Areas.Admin.Models;

namespace TTTA.Models
{
    public class DataContext: DbContext
    {
        public DataContext(DbContextOptions<DataContext> options) 
            : base(options) { }
        public DbSet<Users> Users { get; set; }
        public DbSet<Teachers> Teachers { get; set; }

        public DbSet<Students> Students { get; set; }
        public DbSet<Parents> Parents { get; set; }
        public DbSet<Courses> Courses { get; set; }
        public DbSet<Classes> Classes { get; set; }
        public DbSet<Enrollments> Enrollments { get; set; }
        public DbSet<Classrooms> Classrooms { get; set; }
        public DbSet<CourseScheduleGroups> CourseScheduleGroups { get; set; }
        public DbSet<CourseSchedules> CourseSchedules { get; set; }
        public DbSet<CourseRegistrationSelections> CourseRegistrationSelections { get; set; }
        public DbSet<CourseRegistrations> CourseRegistrations { get; set; }
        public DbSet<Rooms> Rooms { get; set; }
        public DbSet<ClassSessions> ClassSessions { get; set; }
        public DbSet<Attendances> Attendances { get; set; }
        public DbSet<StudentAttendanceScores> StudentAttendanceScores { get; set; }
        public DbSet<TeacherAttendances> TeacherAttendances { get; set; }
        public DbSet<Grades> Grades { get; set; }
        public DbSet<StudentCourseFees> StudentCourseFees { get; set; }
        public DbSet<StudentPayments> StudentPayments { get; set; }
        public DbSet<TeacherSalaries> TeacherSalaries { get; set; }
        public DbSet<Posts> Posts { get; set; }
        public DbSet<Consultations> Consultations { get; set; }
        public DbSet<TeacherReports> TeacherReports { get; set; }
        public DbSet<Notifications> Notifications { get; set; }
        public DbSet<NotificationReads> NotificationReads { get; set; }

    }
}
