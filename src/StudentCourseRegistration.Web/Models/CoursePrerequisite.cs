namespace StudentCourseRegistration.Web.Models;

/// <summary>Links a course to a directly required course using two foreign keys to the course table.</summary>
public class CoursePrerequisite
{
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public int PrerequisiteCourseId { get; set; }
    public Course PrerequisiteCourse { get; set; } = null!;
}
