namespace StudentCourseRegistration.Web.Models;

public class CourseCompletion
{
    public int StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public DateOnly CompletedOn { get; set; }
}
