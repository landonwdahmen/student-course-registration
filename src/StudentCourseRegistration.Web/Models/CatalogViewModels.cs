namespace StudentCourseRegistration.Web.Models;

public class CatalogQuery
{
    public string? Search { get; set; }
    public int? SemesterId { get; set; }
    public string? Sort { get; set; }
}

public record CatalogSemester(int Id, AcademicTerm Term, int Year)
{
    public string Label => $"{Term} {Year}";
}

public record CatalogPrerequisite(int CourseId, string Number, string Name);

public record CatalogCourse(
    int OfferingId, string Number, string Name, int Credits, IReadOnlyList<CatalogPrerequisite> Prerequisites);

public record CatalogGroup(CatalogSemester Semester, IReadOnlyList<CatalogCourse> Courses);

public record CatalogViewModel(
    CatalogQuery Query, IReadOnlyList<CatalogSemester> Semesters, IReadOnlyList<CatalogGroup> Groups)
{
    public RegistrationOptions? Registration { get; init; }
}

public record CatalogDetails(
    CatalogCourse Course, string Description, CatalogSemester Semester, DateOnly StartsOn, DateOnly EndsOn);

public record CatalogDetailsViewModel(CatalogQuery Query, CatalogDetails Details, RegistrationOptions Registration);
