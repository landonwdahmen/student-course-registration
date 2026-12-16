namespace StudentCourseRegistration.Web.Models;

public record RegistrationStatusCount(RegistrationStatus Status, int Count);

public record SemesterRegistrationSummary(CatalogSemester Semester, IReadOnlyList<RegistrationStatusCount> Counts,
    int ApprovedCredits);

public record StudentDashboardViewModel(IReadOnlyList<SemesterRegistrationSummary> Semesters)
{
    public int Count(RegistrationStatus status) =>
        Semesters.Sum(semester => semester.Counts.Where(count => count.Status == status).Sum(count => count.Count));
}
