namespace StudentCourseRegistration.Web.Models;

public enum AcademicTerm
{
    Spring = 1,
    Summer = 2,
    Fall = 3
}

public class Semester
{
    public int Id { get; set; }
    public AcademicTerm Term { get; set; }
    public int Year { get; set; }
    public DateOnly StartsOn { get; set; }
    public DateOnly EndsOn { get; set; }

    public ICollection<CourseOffering> Offerings { get; } = new List<CourseOffering>();
}
