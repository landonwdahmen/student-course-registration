namespace StudentCourseRegistration.Web.Models;

public class RegistrationInput
{
    public List<int> OfferingIds { get; set; } = [];
    public CatalogQuery Query { get; set; } = new();
}

public record RegistrationOption(RegistrationStatus? ExistingStatus, IReadOnlyList<CatalogPrerequisite> Missing)
{
    public string Eligibility => Missing.Count == 0 ? "Prerequisites met" : $"Missing: {MissingNumbers}";

    public string MissingNumbers => string.Join(", ", Missing.Take(8).Select(p => p.Number))
        + (Missing.Count > 8 ? $" and {Missing.Count - 8} more" : "");
}

public record RegistrationOptions(bool HasStudentProfile, IReadOnlyDictionary<int, RegistrationOption> ByOffering);

public record RegistrationOutcome(int OfferingId, string Message, bool Succeeded = false);

public record RegistrationSubmission(string? Error, IReadOnlyList<RegistrationOutcome> Outcomes);
