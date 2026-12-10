using StudentCourseRegistration.Web.Models;

namespace StudentCourseRegistration.Web.Services;

internal static class OfferingAvailability
{
    public static IQueryable<CourseOffering> AvailableOn(this IQueryable<CourseOffering> offerings, DateOnly date)
        => offerings.Where(o => o.Semester.EndsOn >= date);
}
