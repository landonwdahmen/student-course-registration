using StudentCourseRegistration.Web.Models;

namespace StudentCourseRegistration.Web.Services;

public interface ICourseCatalog
{
    Task<CatalogViewModel> BrowseAsync(CatalogQuery query, CancellationToken cancellationToken);
    Task<CatalogDetails?> FindAsync(int offeringId, CancellationToken cancellationToken);
}
