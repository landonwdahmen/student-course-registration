namespace StudentCourseRegistration.Web.Models;

/// <summary>Associates a course with a semester. Registration targets this offering so the same course can recur.</summary>
public class CourseOffering
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public int SemesterId { get; set; }
    public Semester Semester { get; set; } = null!;
    public ICollection<Registration> Registrations { get; } = new List<Registration>();
}
