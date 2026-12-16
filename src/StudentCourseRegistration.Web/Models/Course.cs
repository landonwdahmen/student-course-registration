namespace StudentCourseRegistration.Web.Models;

/// <summary>Describes a subject independent of any semester in which it is offered.</summary>
public class Course
{
    public int Id { get; set; }
    public required string Number { get; set; }
    public required string Name { get; set; }
    public required string Description { get; set; }
    public int Credits { get; set; }

    public ICollection<CourseOffering> Offerings { get; } = new List<CourseOffering>();
    public ICollection<CoursePrerequisite> Prerequisites { get; } = new List<CoursePrerequisite>();
}
