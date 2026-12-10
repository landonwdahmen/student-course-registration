using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentCourseRegistration.Web.Models;
using StudentCourseRegistration.Web.Services;

namespace StudentCourseRegistration.Web.Controllers;

[Authorize(Roles = RoleNames.Student)]
public class CourseCatalogController(ICourseCatalog catalog) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] CatalogQuery query, CancellationToken cancellationToken)
        => View(await catalog.BrowseAsync(query, cancellationToken));

    [HttpGet]
    public async Task<IActionResult> Details(int id, [FromQuery] CatalogQuery query, CancellationToken cancellationToken)
    {
        var details = await catalog.FindAsync(id, cancellationToken);
        return details is null ? NotFound() : View(new CatalogDetailsViewModel(query, details));
    }
}
