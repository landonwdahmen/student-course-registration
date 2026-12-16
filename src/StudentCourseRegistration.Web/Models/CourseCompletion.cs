namespace StudentCourseRegistration.Web.Models;

/// <summary>Records when a student completed a course. Eligibility uses this date and course ID.</summary>
public class CourseCompletion
{
    public int StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public DateOnly CompletedOn { get; set; }
}
