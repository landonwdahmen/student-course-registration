using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StudentCourseRegistration.Web.Models;
using StudentCourseRegistration.Web.Services;

namespace StudentCourseRegistration.Web.Controllers;

/// <summary>Returns a student-specific catalog and eligibility indicators as explicit JSON DTOs.</summary>
[ApiController]
[Route("api/course-offerings")]
[Authorize(Roles = RoleNames.Student)]
public class CatalogApiController(ICourseCatalog catalog, RegistrationService registration,
    UserManager<ApplicationUser> userManager) : ControllerBase
{
    [HttpGet]
    public async Task<CatalogResponse> Browse([FromQuery] CatalogApiQuery query, CancellationToken cancellationToken)
    {
        var page = await catalog.BrowseAsync(new CatalogQuery
        {
            Search = query.Search,
            SemesterId = query.SemesterId,
            Sort = query.Sort
        }, cancellationToken);
        var options = await registration.GetOptionsAsync(userManager.GetUserId(User),
            page.Groups.SelectMany(group => group.Courses).ToList(), cancellationToken);

        var filters = new CatalogFilterResponse(page.Query.Search!, page.Query.SemesterId, page.Query.Sort!);
        var groups = page.Groups.Select(group => new CatalogTermResponse(group.Semester.Id, group.Semester.Label,
            group.Courses.Select(course =>
            {
                var option = options.ByOffering.GetValueOrDefault(course.OfferingId);
                var detailsUrl = Url.Action(nameof(CourseCatalogController.Details), "CourseCatalog", new
                {
                    id = course.OfferingId,
                    search = filters.Search,
                    semesterId = filters.SemesterId,
                    sort = filters.Sort
                })!;
                return new CatalogOfferingResponse(course.OfferingId, course.Number, course.Name, course.Credits,
                    course.Prerequisites.Select(p => p.Number).ToList(),
                    course.Prerequisites.Count == 0 ? null : option?.Eligibility,
                    option?.Missing.Count > 0, option?.ExistingStatus?.ToString(),
                    option is { ExistingStatus: null }, option?.CanResubmit == true, detailsUrl);
            }).ToList())).ToList();
        return new CatalogResponse(filters, options.HasStudentProfile, groups);
    }
}
