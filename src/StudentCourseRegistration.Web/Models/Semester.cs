namespace StudentCourseRegistration.Web.Models;

public enum AcademicTerm
{
    Spring = 1,
    Summer = 2,
    Fall = 3
}

/// <summary>Defines the term dates and year used to group offerings and determine availability.</summary>
public class Semester
{
    public int Id { get; set; }
    public AcademicTerm Term { get; set; }
    public int Year { get; set; }
    public DateOnly StartsOn { get; set; }
    public DateOnly EndsOn { get; set; }

    public ICollection<CourseOffering> Offerings { get; } = new List<CourseOffering>();
}
