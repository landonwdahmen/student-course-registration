using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using StudentCourseRegistration.Web.Models;

namespace StudentCourseRegistration.Web.Data;

/// <summary>Combines Identity tables with the academic model and configures the database constraints that enforce its relationships.</summary>
public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : IdentityDbContext<ApplicationUser>(options)
{
    public const string UniqueStudentOffering = "IX_Registrations_StudentId_CourseOfferingId";

    public DbSet<Student> Students => Set<Student>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Semester> Semesters => Set<Semester>();
    public DbSet<CourseOffering> CourseOfferings => Set<CourseOffering>();
    public DbSet<CoursePrerequisite> CoursePrerequisites => Set<CoursePrerequisite>();
    public DbSet<CourseCompletion> CourseCompletions => Set<CourseCompletion>();
    public DbSet<Registration> Registrations => Set<Registration>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Student>(student =>
        {
            student.HasOne(s => s.ApplicationUser).WithOne(u => u.Student)
                .HasForeignKey<Student>(s => s.ApplicationUserId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Course>(course =>
        {
            course.Property(c => c.Number).HasMaxLength(16).IsRequired();
            course.Property(c => c.Name).HasMaxLength(120).IsRequired();
            course.Property(c => c.Description).HasMaxLength(2000).IsRequired();
            course.HasIndex(c => c.Number).IsUnique();
            course.ToTable(table => table.HasCheckConstraint("CK_Courses_PositiveCredits", """
                "Credits" > 0
                """));
        });

        builder.Entity<Semester>(semester =>
        {
            semester.HasIndex(s => new { s.Term, s.Year }).IsUnique();
            semester.ToTable(table =>
            {
                table.HasCheckConstraint("CK_Semesters_Term", "\"Term\" BETWEEN 1 AND 3");
                table.HasCheckConstraint("CK_Semesters_DateOrder", "\"StartsOn\" <= \"EndsOn\"");
            });
        });

        builder.Entity<CourseOffering>(offering =>
        {
            offering.HasIndex(o => new { o.CourseId, o.SemesterId }).IsUnique();
            offering.HasOne(o => o.Course).WithMany(c => c.Offerings).OnDelete(DeleteBehavior.Restrict);
            offering.HasOne(o => o.Semester).WithMany(s => s.Offerings).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<CoursePrerequisite>(prerequisite =>
        {
            prerequisite.HasKey(p => new { p.CourseId, p.PrerequisiteCourseId });
            prerequisite.HasOne(p => p.Course).WithMany(c => c.Prerequisites).OnDelete(DeleteBehavior.Restrict);
            prerequisite.HasOne(p => p.PrerequisiteCourse).WithMany().OnDelete(DeleteBehavior.Restrict);
            prerequisite.ToTable(table => table.HasCheckConstraint("CK_CoursePrerequisites_DifferentCourses", """
                "CourseId" <> "PrerequisiteCourseId"
                """));
        });

        builder.Entity<CourseCompletion>(completion =>
        {
            completion.HasKey(c => new { c.StudentId, c.CourseId });
            completion.HasOne(c => c.Student).WithMany(s => s.Completions).OnDelete(DeleteBehavior.Restrict);
            completion.HasOne(c => c.Course).WithMany().OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Registration>(registration =>
        {
            registration.HasIndex(r => new { r.StudentId, r.CourseOfferingId })
                .IsUnique().HasDatabaseName(UniqueStudentOffering);
            registration.HasOne(r => r.Student).WithMany(s => s.Registrations).OnDelete(DeleteBehavior.Restrict);
            registration.HasOne(r => r.CourseOffering).WithMany(o => o.Registrations).OnDelete(DeleteBehavior.Restrict);
            registration.HasOne(r => r.DecidedByUser).WithMany().OnDelete(DeleteBehavior.Restrict);
            // Npgsql maps a uint row version to the PostgreSQL xmin system column.
            registration.Property(r => r.Version).IsRowVersion();
            registration.ToTable(table => table.HasCheckConstraint("CK_Registrations_Status", "\"Status\" BETWEEN 1 AND 5"));
        });
    }
}
