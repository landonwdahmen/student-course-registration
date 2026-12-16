using Microsoft.EntityFrameworkCore;
using StudentCourseRegistration.Web.Data;
using StudentCourseRegistration.Web.Models;

namespace StudentCourseRegistration.Web.Services;

/// <summary>Queries available offerings, applies normalized filters and projects semester groups for both catalog endpoints.</summary>
public class CourseCatalog(ApplicationDbContext db, TimeProvider clock) : ICourseCatalog
{
    private const int MaxSearchLength = 120;

    public async Task<CatalogViewModel> BrowseAsync(CatalogQuery query, CancellationToken cancellationToken)
    {
        var available = AvailableOfferings();
        var semesters = await available.Select(o => o.Semester).Distinct()
            .OrderBy(s => s.StartsOn).ThenBy(s => s.Id)
            .Select(s => new CatalogSemester(s.Id, s.Term, s.Year))
            .ToListAsync(cancellationToken);

        var search = query.Search?.Replace("\0", "").Trim() ?? "";
        if (search.Length > MaxSearchLength)
        {
            var length = char.IsHighSurrogate(search[MaxSearchLength - 1]) ? MaxSearchLength - 1 : MaxSearchLength;
            search = search[..length].TrimEnd();
        }
        var semesterId = semesters.Any(s => s.Id == query.SemesterId) ? query.SemesterId : null;
        var sort = query.Sort is "number-desc" or "name-asc" or "name-desc" or "semester-asc" or "semester-desc"
            ? query.Sort : "number-asc";

        if (semesterId is not null)
            available = available.Where(o => o.SemesterId == semesterId);
        if (search.Length > 0)
        {
            // Treat PostgreSQL pattern characters as literal search text.
            var pattern = "%" + search.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_") + "%";
            available = available.Where(o => EF.Functions.ILike(o.Course.Number, pattern, "!")
                || EF.Functions.ILike(o.Course.Name, pattern, "!"));
        }

        var bySemester = sort == "semester-desc"
            ? available.OrderByDescending(o => o.Semester.StartsOn).ThenByDescending(o => o.SemesterId)
            : available.OrderBy(o => o.Semester.StartsOn).ThenBy(o => o.SemesterId);
        var sorted = sort switch
        {
            "number-desc" => bySemester.ThenByDescending(o => o.Course.Number),
            "name-asc" => bySemester.ThenBy(o => o.Course.Name).ThenBy(o => o.Course.Number),
            "name-desc" => bySemester.ThenByDescending(o => o.Course.Name).ThenBy(o => o.Course.Number),
            _ => bySemester.ThenBy(o => o.Course.Number)
        };

        var rows = await sorted.Select(o => new
        {
            Semester = new CatalogSemester(o.SemesterId, o.Semester.Term, o.Semester.Year),
            Course = new CatalogCourse(o.Id, o.Course.Number, o.Course.Name, o.Course.Credits,
                o.Course.Prerequisites.OrderBy(p => p.PrerequisiteCourse.Number)
                    .Select(p => new CatalogPrerequisite(p.PrerequisiteCourseId,
                        p.PrerequisiteCourse.Number, p.PrerequisiteCourse.Name)).ToList())
        }).ToListAsync(cancellationToken);

        var groups = rows.GroupBy(r => r.Semester)
            .Select(g => new CatalogGroup(g.Key, g.Select(r => r.Course).ToList())).ToList();

        return new CatalogViewModel(new CatalogQuery { Search = search, SemesterId = semesterId, Sort = sort },
            semesters, groups);
    }

    public async Task<CatalogDetails?> FindAsync(int offeringId, CancellationToken cancellationToken)
    {
        return await AvailableOfferings().Where(o => o.Id == offeringId)
            .Select(o => new CatalogDetails(
                new CatalogCourse(o.Id, o.Course.Number, o.Course.Name, o.Course.Credits,
                    o.Course.Prerequisites.OrderBy(p => p.PrerequisiteCourse.Number)
                        .Select(p => new CatalogPrerequisite(p.PrerequisiteCourseId,
                            p.PrerequisiteCourse.Number, p.PrerequisiteCourse.Name)).ToList()),
                o.Course.Description, new CatalogSemester(o.SemesterId, o.Semester.Term, o.Semester.Year),
                o.Semester.StartsOn, o.Semester.EndsOn))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private IQueryable<CourseOffering> AvailableOfferings()
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        return db.CourseOfferings.AsNoTracking().AvailableOn(today);
    }
}
