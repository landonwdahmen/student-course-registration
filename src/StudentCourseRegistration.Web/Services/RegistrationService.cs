using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudentCourseRegistration.Web.Data;
using StudentCourseRegistration.Web.Models;

namespace StudentCourseRegistration.Web.Services;

/// <summary>Applies ownership, eligibility and lifecycle rules for both MVC and API registration operations.</summary>
public class RegistrationService(ApplicationDbContext db, TimeProvider clock)
{
    public const int MaxOfferings = 20;
    private const string Stale = "This registration has changed. Review the current status before trying again.";

    public async Task<StudentRegistrations> ListForStudentAsync(string? userId, CancellationToken cancellationToken)
    {
        var studentId = await FindStudentIdAsync(userId, cancellationToken);
        if (studentId is null)
            return new StudentRegistrations(false, []);

        var rows = await Rows(db.Registrations.Where(r => r.StudentId == studentId)
            .OrderBy(r => r.CourseOffering.Semester.StartsOn).ThenBy(r => r.CourseOffering.Course.Number))
            .ToListAsync(cancellationToken);
        return new StudentRegistrations(true, rows);
    }

    public async Task<RegistrationRequests> ListRequestsAsync(RegistrationStatus? status, int? semesterId,
        CancellationToken cancellationToken)
    {
        var query = db.Registrations.AsQueryable();
        if (status.HasValue)
            query = query.Where(r => r.Status == status);
        if (semesterId.HasValue)
            query = query.Where(r => r.CourseOffering.SemesterId == semesterId);

        var semesters = await db.Semesters.OrderByDescending(s => s.StartsOn)
            .Select(s => new CatalogSemester(s.Id, s.Term, s.Year)).ToListAsync(cancellationToken);
        var rows = await Rows(query.OrderByDescending(r => r.RequestedAtUtc).ThenByDescending(r => r.Id))
            .ToListAsync(cancellationToken);
        return new RegistrationRequests(status, semesterId, semesters, rows);
    }

    public async Task<RegistrationReview?> ReviewAsync(int id, CancellationToken cancellationToken)
    {
        var row = await Rows(db.Registrations.Where(r => r.Id == id)).SingleOrDefaultAsync(cancellationToken);
        if (row is null)
            return null;

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        return await db.Registrations.Where(r => r.Id == id).Select(r => new RegistrationReview(
            row, r.CourseOffering.Semester.EndsOn >= today,
            r.CourseOffering.Course.Prerequisites.OrderBy(p => p.PrerequisiteCourse.Number)
                .Select(p => new PrerequisiteReview(p.PrerequisiteCourse.Number, p.PrerequisiteCourse.Name,
                    r.Student.Completions.Where(c => c.CourseId == p.PrerequisiteCourseId)
                        .Select(c => (DateOnly?)c.CompletedOn).FirstOrDefault(),
                    r.Student.Completions.Any(c => c.CourseId == p.PrerequisiteCourseId && c.CompletedOn <= today)))
                .ToList())).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<RegistrationOutcome> DecideAsync(string? administratorId, RegistrationChange change, bool approve,
        CancellationToken cancellationToken)
    {
        var isAdministrator = await (from membership in db.UserRoles
                                     join role in db.Roles on membership.RoleId equals role.Id
                                     where membership.UserId == administratorId && role.Name == RoleNames.Administrator
                                     select membership).AnyAsync(cancellationToken);
        if (!isAdministrator)
            return new RegistrationOutcome(change.Id, "An administrator account is required.");

        var registration = await db.Registrations.SingleOrDefaultAsync(r => r.Id == change.Id, cancellationToken);
        if (registration is null)
            return new RegistrationOutcome(change.Id, "Registration request was not found.");
        if (registration.Version != change.Version)
            return new RegistrationOutcome(change.Id, Stale);
        if (registration.Status != RegistrationStatus.Pending)
            return new RegistrationOutcome(change.Id, "Only Pending requests can be approved or denied.");

        var now = clock.GetUtcNow();
        if (approve)
        {
            var error = await CheckEligibilityAsync(registration, now, cancellationToken);
            if (error is not null)
                return new RegistrationOutcome(change.Id, error);
        }

        registration.Status = approve ? RegistrationStatus.Approved : RegistrationStatus.Denied;
        registration.DecidedByUserId = administratorId;
        registration.DecidedAtUtc = now;
        return await SaveChangeAsync(registration, $"Request {registration.Status.ToString().ToLowerInvariant()}.",
            cancellationToken);
    }

    public async Task<RegistrationOutcome> ResubmitAsync(string? userId, int offeringId, uint? version,
        CancellationToken cancellationToken)
    {
        var registration = await db.Registrations.SingleOrDefaultAsync(r => r.Student.ApplicationUserId == userId
            && r.CourseOfferingId == offeringId, cancellationToken);
        if (registration is null)
            return new RegistrationOutcome(offeringId, "An existing registration for this offering was not found.");
        if (registration.Version != version)
            return new RegistrationOutcome(offeringId, Stale);
        if (registration.Status is not (RegistrationStatus.Denied or RegistrationStatus.Withdrawn or RegistrationStatus.Dropped))
            return new RegistrationOutcome(offeringId, "Only Denied, Withdrawn or Dropped registrations can be resubmitted.");

        var now = clock.GetUtcNow();
        var error = await CheckEligibilityAsync(registration, now, cancellationToken);
        if (error is not null)
            return new RegistrationOutcome(offeringId, error);

        registration.Status = RegistrationStatus.Pending;
        registration.RequestedAtUtc = now;
        registration.DecidedByUserId = null;
        registration.DecidedAtUtc = null;
        return await SaveChangeAsync(registration, "Request resubmitted. Pending administrator review.", cancellationToken);
    }

    public async Task<RegistrationSubmission> ManageAsync(string? userId, IReadOnlyList<string> selections, bool drop,
        CancellationToken cancellationToken)
    {
        if (selections.Count == 0)
            return new RegistrationSubmission("Select at least one registration.", []);
        if (selections.Count > MaxOfferings)
            return new RegistrationSubmission($"Select up to {MaxOfferings} registrations per submission.", []);

        var outcomes = new List<RegistrationOutcome>();
        var seen = new HashSet<int>();
        var required = drop ? RegistrationStatus.Approved : RegistrationStatus.Pending;
        foreach (var selection in selections)
        {
            var parts = selection?.Split(':', 2);
            if (parts is not { Length: 2 } || !int.TryParse(parts[0], out var id) || !uint.TryParse(parts[1], out var version))
            {
                outcomes.Add(new RegistrationOutcome(0, "A registration selection was invalid. Review the list and try again."));
                continue;
            }

            if (!seen.Add(id))
                continue;
            var registration = await db.Registrations.Include(r => r.CourseOffering).ThenInclude(o => o.Course)
                .Include(r => r.CourseOffering).ThenInclude(o => o.Semester)
                .SingleOrDefaultAsync(r => r.Id == id && r.Student.ApplicationUserId == userId, cancellationToken);
            if (registration is null)
            {
                outcomes.Add(new RegistrationOutcome(id, "A selected registration was not found in your account."));
                continue;
            }

            var offering = registration.CourseOffering;
            var label = $"{offering.Course.Number} ({offering.Semester.Term} {offering.Semester.Year})";
            if (registration.Version != version)
                outcomes.Add(new RegistrationOutcome(id, $"{label}: {Stale}"));
            else if (registration.Status != required)
                outcomes.Add(new RegistrationOutcome(id, $"{label}: This action requires {required} status."));
            else
            {
                registration.Status = drop ? RegistrationStatus.Dropped : RegistrationStatus.Withdrawn;
                outcomes.Add(await SaveChangeAsync(registration, $"{label}: {registration.Status}.", cancellationToken));
            }
        }

        return new RegistrationSubmission(null, outcomes);
    }

    private static IQueryable<RegistrationRow> Rows(IQueryable<Registration> query)
        => query.Select(r => new RegistrationRow(r.Id, r.Version, r.Student.ApplicationUser.UserName!,
            r.CourseOffering.Course.Number, r.CourseOffering.Course.Name, r.CourseOffering.Course.Credits,
            new CatalogSemester(r.CourseOffering.SemesterId, r.CourseOffering.Semester.Term, r.CourseOffering.Semester.Year),
            r.Status, r.RequestedAtUtc, r.DecidedAtUtc, r.DecidedByUser == null ? null : r.DecidedByUser.UserName));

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
        var offerings = await Offerings(ids, today).ToDictionaryAsync(o => o.Id, cancellationToken);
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
            if (offering.IsAvailable && option.ExistingStatus is { } status)
                outcomes.Add(new RegistrationOutcome(id, $"{label}: A registration record already exists ({status})."));
            else if (EligibilityError(offering.IsAvailable, option) is { } error)
                outcomes.Add(new RegistrationOutcome(id, $"{label}: {error}"));
            else
                outcomes.Add(await SavePendingAsync(studentId.Value, id, label, now, cancellationToken));
        }

        return new RegistrationSubmission(null, outcomes);
    }

    private IQueryable<OfferingEligibility> Offerings(int[] ids, DateOnly today)
    {
        var available = db.CourseOfferings.AvailableOn(today);
        return db.CourseOfferings.Where(o => ids.Contains(o.Id))
            .Select(o => new OfferingEligibility(o.Id, o.Course.Number, o.Semester.Term, o.Semester.Year,
                available.Any(a => a.Id == o.Id),
                o.Course.Prerequisites.OrderBy(p => p.PrerequisiteCourse.Number)
                    .Select(p => new CatalogPrerequisite(p.PrerequisiteCourseId,
                        p.PrerequisiteCourse.Number, p.PrerequisiteCourse.Name)).ToList()));
    }

    private async Task<string?> CheckEligibilityAsync(Registration registration, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var offering = await Offerings([registration.CourseOfferingId], today).SingleAsync(cancellationToken);
        var completed = await CompletedAsync(registration.StudentId, today, cancellationToken);
        return EligibilityError(offering.IsAvailable, new RegistrationOption(null,
            offering.Prerequisites.Where(p => !completed.Contains(p.CourseId)).ToList()));
    }

    private static string? EligibilityError(bool available, RegistrationOption option)
    {
        if (!available)
            return "This offering is no longer available.";
        return option.Missing.Count > 0 ? $"Missing completed prerequisites: {option.MissingNumbers}." : null;
    }

    private async Task<RegistrationOutcome> SaveChangeAsync(Registration registration, string message,
        CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return new RegistrationOutcome(registration.Id, message, true);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another write changed xmin after the version check. Detach the stale row before the next batch item.
            db.Entry(registration).State = EntityState.Detached;
            return new RegistrationOutcome(registration.Id, Stale);
        }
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

    // Read the current student's academic history only. Registrations and future-dated completions confer no credit.
    private async Task<HashSet<int>> CompletedAsync(int studentId, DateOnly today, CancellationToken cancellationToken)
        => (await db.CourseCompletions.Where(c => c.StudentId == studentId && c.CompletedOn <= today)
            .Select(c => c.CourseId).ToListAsync(cancellationToken)).ToHashSet();

    private Task<Dictionary<int, (RegistrationStatus Status, uint Version)>> ExistingAsync(int studentId, int[] ids,
        CancellationToken cancellationToken)
        => db.Registrations.Where(r => r.StudentId == studentId && ids.Contains(r.CourseOfferingId))
            .Select(r => new { r.CourseOfferingId, r.Status, r.Version })
            .ToDictionaryAsync(r => r.CourseOfferingId, r => (r.Status, r.Version), cancellationToken);

    private static RegistrationOption GetOption(int offeringId, IReadOnlyList<CatalogPrerequisite> prerequisites,
        Dictionary<int, (RegistrationStatus Status, uint Version)> existing, HashSet<int> completed)
    {
        var missing = prerequisites.Where(p => !completed.Contains(p.CourseId)).ToList();
        return existing.TryGetValue(offeringId, out var registration)
            ? new RegistrationOption(registration.Status, missing) { Version = registration.Version }
            : new RegistrationOption(null, missing);
    }

    private sealed record OfferingEligibility(int Id, string Number, AcademicTerm Term, int Year, bool IsAvailable,
        IReadOnlyList<CatalogPrerequisite> Prerequisites);
}
