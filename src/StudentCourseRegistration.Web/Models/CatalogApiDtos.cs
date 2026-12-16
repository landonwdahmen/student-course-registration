using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using StudentCourseRegistration.Web.Services;

namespace StudentCourseRegistration.Web.Models;

/// <summary>Binds supported catalog query string values before the API calls the catalog service.</summary>
public sealed class CatalogApiQuery
{
    [StringLength(120)]
    public string? Search { get; init; }

    [Range(1, int.MaxValue)]
    public int? SemesterId { get; init; }

    [StringLength(20)]
    public string? Sort { get; init; }
}

public sealed record CatalogResponse(CatalogFilterResponse Filters, bool HasStudentProfile,
    IReadOnlyList<CatalogTermResponse> Groups);

public sealed record CatalogFilterResponse(string Search, int? SemesterId, string Sort);

public sealed record CatalogTermResponse(int SemesterId, string Label, IReadOnlyList<CatalogOfferingResponse> Courses);

public sealed record CatalogOfferingResponse(int OfferingId, string Number, string Name, int Credits,
    IReadOnlyList<string> Prerequisites, string? Eligibility, bool MissingPrerequisites, string? RegistrationStatus,
    bool CanRequest, bool CanResubmit, string DetailsUrl);

// Bind only the intended request fields. Student ownership comes from the authenticated cookie.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateRegistrationsRequest : IValidatableObject
{
    [Required, MinLength(1), MaxLength(RegistrationService.MaxOfferings)]
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int[]? OfferingIds { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (OfferingIds?.Any(id => id <= 0) == true)
            yield return new ValidationResult("Offering IDs must be positive integers.", [nameof(OfferingIds)]);
    }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ResubmitRegistrationRequest
{
    [Required]
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public uint? Version { get; init; }
}

public sealed record RegistrationResponse(IReadOnlyList<RegistrationResultResponse> Outcomes);

public sealed record RegistrationResultResponse(int OfferingId, bool Succeeded, string? Status, string Message);
