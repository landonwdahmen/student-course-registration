using StudentCourseRegistration.Web.Models;

namespace StudentCourseRegistration.Web.Services;

/// <summary>Defines the read operations shared by the MVC and API controllers.</summary>
public interface ICourseCatalog
{
    Task<CatalogViewModel> BrowseAsync(CatalogQuery query, CancellationToken cancellationToken);
    Task<CatalogDetails?> FindAsync(int offeringId, CancellationToken cancellationToken);
}
