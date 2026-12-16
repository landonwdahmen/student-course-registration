namespace StudentCourseRegistration.Web.Models;

public enum RegistrationStatus
{
    Pending = 1,
    Approved = 2,
    Denied = 3,
    Withdrawn = 4,
    Dropped = 5
}

/// <summary>Stores the current request or enrollment state for one student and offering, including decision metadata.</summary>
public class Registration
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public int CourseOfferingId { get; set; }
    public CourseOffering CourseOffering { get; set; } = null!;
    public RegistrationStatus Status { get; set; } = RegistrationStatus.Pending;
    public DateTimeOffset RequestedAtUtc { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public string? DecidedByUserId { get; set; }
    public ApplicationUser? DecidedByUser { get; set; }
    public uint Version { get; private set; }
}
