using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StudentCourseRegistration.Web.Models;
using StudentCourseRegistration.Web.Services;

namespace StudentCourseRegistration.Web.Controllers;

/// <summary>Binds JSON requests and delegates to the same registration rules used by MVC.</summary>
[ApiController]
[Route("api/registrations")]
[Authorize(Roles = RoleNames.Student)]
[Consumes("application/json")]
[RequestSizeLimit(4096)]
public class RegistrationsApiController(RegistrationService registration, UserManager<ApplicationUser> userManager)
    : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<RegistrationResponse>> Create(CreateRegistrationsRequest request,
        CancellationToken cancellationToken)
    {
        var submission = await registration.RequestAsync(userManager.GetUserId(User), request.OfferingIds!,
            cancellationToken);
        if (submission.Error is not null)
        {
            ModelState.AddModelError("offeringIds", submission.Error);
            return ValidationProblem(ModelState);
        }

        return new RegistrationResponse(submission.Outcomes.Select(ToResponse).ToList());
    }

    [HttpPost("{offeringId}/resubmit")]
    public async Task<RegistrationResponse> Resubmit([FromRoute, Range(1, int.MaxValue)] int offeringId,
        ResubmitRegistrationRequest request, CancellationToken cancellationToken)
    {
        var outcome = await registration.ResubmitAsync(userManager.GetUserId(User), offeringId, request.Version,
            cancellationToken);
        return new RegistrationResponse([ToResponse(outcome with { OfferingId = offeringId })]);
    }

    private static RegistrationResultResponse ToResponse(RegistrationOutcome outcome)
        => new(outcome.OfferingId, outcome.Succeeded,
            outcome.Succeeded ? nameof(RegistrationStatus.Pending) : null, outcome.Message);
}
