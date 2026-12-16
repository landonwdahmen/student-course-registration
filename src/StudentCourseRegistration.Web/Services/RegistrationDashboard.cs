using Microsoft.EntityFrameworkCore;
using StudentCourseRegistration.Web.Data;
using StudentCourseRegistration.Web.Models;

namespace StudentCourseRegistration.Web.Services;

/// <summary>Projects registration counts and approved credits from PostgreSQL for the two dashboard audiences.</summary>
public class RegistrationDashboard(ApplicationDbContext db)
{
    public async Task<StudentDashboardViewModel> ForStudentAsync(string? userId, CancellationToken cancellationToken)
    {
        var rows = await db.Registrations
            .Where(r => r.Student.ApplicationUserId == userId)
            .GroupBy(r => new
            {
                r.CourseOffering.SemesterId,
                r.CourseOffering.Semester.Term,
                r.CourseOffering.Semester.Year,
                r.CourseOffering.Semester.StartsOn,
                r.Status
            })
            .OrderBy(g => g.Key.StartsOn).ThenBy(g => g.Key.SemesterId)
            .Select(g => new
            {
                Semester = new CatalogSemester(g.Key.SemesterId, g.Key.Term, g.Key.Year),
                g.Key.Status,
                Count = g.Count(),
                ApprovedCredits = g.Sum(r => r.Status == RegistrationStatus.Approved ? r.CourseOffering.Course.Credits : 0)
            }).ToListAsync(cancellationToken);

        return new StudentDashboardViewModel(rows.GroupBy(row => row.Semester)
            .Select(group => new SemesterRegistrationSummary(group.Key,
                group.Select(row => new RegistrationStatusCount(row.Status, row.Count)).ToList(),
                group.Sum(row => row.ApprovedCredits))).ToList());
    }

    public Task<Dictionary<RegistrationStatus, int>> ForAdministratorAsync(CancellationToken cancellationToken)
        => db.Registrations.GroupBy(r => r.Status)
            .Select(g => new RegistrationStatusCount(g.Key, g.Count()))
            .ToDictionaryAsync(row => row.Status, row => row.Count, cancellationToken);
}
