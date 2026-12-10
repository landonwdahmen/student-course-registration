using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudentCourseRegistration.Web.Data;
using StudentCourseRegistration.Web.Models;

namespace StudentCourseRegistration.Web.Services;

public class RegistrationService(ApplicationDbContext db, TimeProvider clock)
{
    public const int MaxOfferings = 20;

    public async Task<RegistrationOptions> GetOptionsAsync(string? userId, IReadOnlyList<CatalogCourse> courses,
        CancellationToken cancellationToken)
    {
        var studentId = await FindStudentIdAsync(userId, cancellationToken);
        if (studentId is null || courses.Count == 0)
            return new RegistrationOptions(studentId is not null, new Dictionary<int, RegistrationOption>());

        var ids = courses.Select(c => c.OfferingId).ToArray();
        var existing = await ExistingAsync(studentId.Value, ids, cancellationToken);
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var completed = await CompletedAsync(studentId.Value, today, cancellationToken);
        return new RegistrationOptions(true, courses.ToDictionary(c => c.OfferingId,
            c => GetOption(c.OfferingId, c.Prerequisites, existing, completed)));
    }

    public async Task<RegistrationSubmission> RequestAsync(string? userId, IReadOnlyList<int> requestedIds,
        CancellationToken cancellationToken)
    {
        if (requestedIds.Count == 0)
            return new RegistrationSubmission("Select at least one course offering.", []);
        if (requestedIds.Count > MaxOfferings)
            return new RegistrationSubmission($"Select up to {MaxOfferings} course offerings per submission.", []);

        var ids = requestedIds.Distinct().ToArray();
        var studentId = await FindStudentIdAsync(userId, cancellationToken);
        if (studentId is null)
        {
            return new RegistrationSubmission(null, ids.Select(id => new RegistrationOutcome(id,
                $"Offering #{id}: A student profile is required to request registration.")).ToList());
        }

        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var available = db.CourseOfferings.AvailableOn(today);
        var offerings = await db.CourseOfferings.AsNoTracking().Where(o => ids.Contains(o.Id))
            .Select(o => new
            {
                o.Id,
                o.Course.Number,
                o.Semester.Term,
                o.Semester.Year,
                IsAvailable = available.Any(a => a.Id == o.Id),
                Prerequisites = o.Course.Prerequisites.OrderBy(p => p.PrerequisiteCourse.Number)
                    .Select(p => new CatalogPrerequisite(p.PrerequisiteCourseId,
                        p.PrerequisiteCourse.Number, p.PrerequisiteCourse.Name)).ToList()
            }).ToDictionaryAsync(o => o.Id, cancellationToken);
        var existing = await ExistingAsync(studentId.Value, ids, cancellationToken);
        var completed = await CompletedAsync(studentId.Value, today, cancellationToken);
        var outcomes = new List<RegistrationOutcome>();

        foreach (var id in ids)
        {
            if (!offerings.TryGetValue(id, out var offering))
            {
                outcomes.Add(new RegistrationOutcome(id, $"Offering #{id}: Course offering was not found."));
                continue;
            }

            var label = $"{offering.Number} ({offering.Term} {offering.Year})";
            var option = GetOption(id, offering.Prerequisites, existing, completed);
            if (!offering.IsAvailable)
                outcomes.Add(new RegistrationOutcome(id, $"{label}: This offering is no longer available."));
            else if (option.ExistingStatus is { } status)
                outcomes.Add(new RegistrationOutcome(id, $"{label}: A registration record already exists ({status})."));
            else if (option.Missing.Count > 0)
                outcomes.Add(new RegistrationOutcome(id, $"{label}: Missing completed prerequisites: {option.MissingNumbers}."));
            else
                outcomes.Add(await SavePendingAsync(studentId.Value, id, label, now, cancellationToken));
        }

        return new RegistrationSubmission(null, outcomes);
    }

    private async Task<RegistrationOutcome> SavePendingAsync(int studentId, int offeringId, string label,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        var registration = new Registration { StudentId = studentId, CourseOfferingId = offeringId, RequestedAtUtc = now };
        db.Registrations.Add(registration);
        try
        {
            // Each eligible offering is saved independently so a duplicate cannot undo other requests.
            await db.SaveChangesAsync(cancellationToken);
            return new RegistrationOutcome(offeringId, $"{label}: Request submitted. Pending administrator review.", true);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: ApplicationDbContext.UniqueStudentOffering
            })
        {
            db.Entry(registration).State = EntityState.Detached;
            return new RegistrationOutcome(offeringId, $"{label}: A registration record already exists.");
        }
    }

    private Task<int?> FindStudentIdAsync(string? userId, CancellationToken cancellationToken)
        => db.Students.Where(s => s.ApplicationUserId == userId).Select(s => (int?)s.Id)
            .SingleOrDefaultAsync(cancellationToken);

    private async Task<HashSet<int>> CompletedAsync(int studentId, DateOnly today, CancellationToken cancellationToken)
        => (await db.CourseCompletions.Where(c => c.StudentId == studentId && c.CompletedOn <= today)
            .Select(c => c.CourseId).ToListAsync(cancellationToken)).ToHashSet();

    private Task<Dictionary<int, RegistrationStatus>> ExistingAsync(int studentId, int[] ids, CancellationToken cancellationToken)
        => db.Registrations.Where(r => r.StudentId == studentId && ids.Contains(r.CourseOfferingId))
            .ToDictionaryAsync(r => r.CourseOfferingId, r => r.Status, cancellationToken);

    private static RegistrationOption GetOption(int offeringId, IReadOnlyList<CatalogPrerequisite> prerequisites,
        Dictionary<int, RegistrationStatus> existing, HashSet<int> completed)
        => new(existing.TryGetValue(offeringId, out var status) ? status : null,
            prerequisites.Where(p => !completed.Contains(p.CourseId)).ToList());
}
