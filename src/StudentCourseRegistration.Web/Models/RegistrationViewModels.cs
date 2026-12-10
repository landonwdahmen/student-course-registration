namespace StudentCourseRegistration.Web.Models;

public class RegistrationInput
{
    public List<int> OfferingIds { get; set; } = [];
    public CatalogQuery Query { get; set; } = new();
}

public record RegistrationOption(RegistrationStatus? ExistingStatus, IReadOnlyList<CatalogPrerequisite> Missing)
{
    public uint? Version { get; init; }
    public bool CanResubmit => ExistingStatus is RegistrationStatus.Denied or RegistrationStatus.Withdrawn or RegistrationStatus.Dropped;

    public string Eligibility => Missing.Count == 0 ? "Prerequisites met" : $"Missing: {MissingNumbers}";

    public string MissingNumbers => string.Join(", ", Missing.Take(8).Select(p => p.Number))
        + (Missing.Count > 8 ? $" and {Missing.Count - 8} more" : "");
}

public record RegistrationOptions(bool HasStudentProfile, IReadOnlyDictionary<int, RegistrationOption> ByOffering);

public record RegistrationOutcome(int OfferingId, string Message, bool Succeeded = false);

public record RegistrationSubmission(string? Error, IReadOnlyList<RegistrationOutcome> Outcomes);

public class RegistrationChange
{
    public int Id { get; set; }
    public uint? Version { get; set; }
}

public record RegistrationRow(int Id, uint Version, string StudentName, string Number, string CourseName,
    int Credits, CatalogSemester Semester, RegistrationStatus Status, DateTimeOffset RequestedAtUtc,
    DateTimeOffset? DecidedAtUtc, string? DecidedBy)
{
    public string RequestTime => RequestedAtUtc.ToString("MMM d, yyyy HH:mm 'UTC'");
    public string? DecisionTime => DecidedAtUtc?.ToString("MMM d, yyyy HH:mm 'UTC'");
}

public record StudentRegistrations(bool HasProfile, IReadOnlyList<RegistrationRow> Rows);

public record RegistrationRequests(RegistrationStatus? Status, int? SemesterId,
    IReadOnlyList<CatalogSemester> Semesters, IReadOnlyList<RegistrationRow> Rows);

public record PrerequisiteReview(string Number, string Name, DateOnly? CompletedOn, bool Satisfied);

public record RegistrationReview(RegistrationRow Row, bool IsAvailable, IReadOnlyList<PrerequisiteReview> Prerequisites);
