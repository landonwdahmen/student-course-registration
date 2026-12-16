namespace StudentCourseRegistration.Web.Models;

/// <summary>Links a student academic profile to one Identity account and owns its completion and registration rows.</summary>
public class Student
{
    public int Id { get; set; }
    public required string ApplicationUserId { get; set; }
    public ApplicationUser ApplicationUser { get; set; } = null!;
    public ICollection<CourseCompletion> Completions { get; } = new List<CourseCompletion>();
    public ICollection<Registration> Registrations { get; } = new List<Registration>();
}
