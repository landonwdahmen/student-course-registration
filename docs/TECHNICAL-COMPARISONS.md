# Technical comparisons

Paths below are relative to `src/StudentCourseRegistration.Web` unless noted.

For a guided trace through the C#, Razor, EF Core and Fetch implementations, use the [junior developer guide](LEARNING.md). Both catalog paths use the same service outcomes. In Version 2.0, the asynchronous client also derives success and failure totals from the API's explicit per-offering result.

| Topic | Implementation and tradeoff |
|---|---|
| MVC form and POST–Redirect–GET vs. Fetch and JSON | `Controllers/CourseCatalogController.cs` binds form values, calls `RegistrationService`, saves feedback in TempData and redirects to a GET that renders the catalog. Browser refresh then repeats the GET. `wwwroot/js/course-catalog.js` sends JSON with Fetch and updates rows or text after awaiting the response. Fetch keeps the current page and supports mixed outcomes in place. It also needs loading, cancellation and uncertain-write handling. Razor supports ordinary navigation and works with JavaScript disabled. |
| MVC controller vs. API controller | `CourseCatalogController` derives from `Controller` and selects Razor views or redirects. `CatalogApiController` and `RegistrationsApiController` derive from `ControllerBase` and use `[ApiController]` for attribute-routed JSON endpoints and automatic validation responses. |
| ViewModels, DTOs and entities | `CatalogViewModel` contains Razor groups, options and form state. `CatalogResponse` and `CreateRegistrationsRequest` define the wire format. `Registration` models persisted state, ownership, timestamps and the PostgreSQL `xmin` version. Explicit projections let UI, wire and persistence shapes evolve independently. |
| Dependency injection vs. direct construction | `Program.cs` registers scoped services and EF Core dependencies. The controllers receive their services through constructors and both write paths use `RegistrationService`. DI manages request lifetimes and allows the test host to supply a fixed `TimeProvider`. Direct construction is appropriate for simple values such as DTO records and makes their inputs visible at the call site. |
| Client-side and server-side validation | JavaScript counts selections and prevents accidental double clicks. The API validates JSON, IDs and batch size. The service checks availability, completed prerequisites and existing rows using current database data. Database constraints and version checks cover races. Browser feedback gives an early response while the server decides what can persist. |
| Authentication and authorization | `AccountController` signs the user in through Identity. `[Authorize(Roles = RoleNames.Student)]` limits access. The service scopes queries to the authenticated user's profile, including when checking a resubmission. Antiforgery validates that an unsafe cookie-authenticated request came from a page issued to the user. |
| HTTP methods and statuses | GET reads catalog results or renders pages. POST changes registration state. The MVC POST uses `302` to redirect to a GET, and the JSON POST returns `200` with item outcomes. The API also uses `400`, `401`, `403`, `404`, `405`, `413`, `415` and `500`. [API contract](API.md) |

## EF Core LINQ and parameterized PostgreSQL

`Services/RegistrationDashboard.cs` filters registrations by the authenticated Identity user ID, follows navigations to the student, offering, semester and course, groups by semester and status, and projects `Count()` and a conditional `Sum(...)` for approved credits. EF Core translates the navigation access into joins and executes the aggregates in PostgreSQL. The student view rolls those small result groups up into totals and per-semester credits.

Here is the equivalent PostgreSQL query for an open Npgsql connection. The positional parameters are the authenticated account ID and the integer value of `RegistrationStatus.Approved`, in that order.

```sql
SELECT sem."Id", sem."Term", sem."Year", r."Status", count(*)::integer,
       sum(CASE WHEN r."Status" = $2 THEN c."Credits" ELSE 0 END)::integer
FROM "Registrations" r
JOIN "Students" st ON st."Id" = r."StudentId"
JOIN "CourseOfferings" o ON o."Id" = r."CourseOfferingId"
JOIN "Semesters" sem ON sem."Id" = o."SemesterId"
JOIN "Courses" c ON c."Id" = o."CourseId"
WHERE st."ApplicationUserId" = $1
GROUP BY sem."Id", sem."Term", sem."Year", sem."StartsOn", r."Status"
ORDER BY sem."StartsOn", sem."Id";
```

```csharp
await using var command = new NpgsqlCommand(sql, connection);
command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = userId });
command.Parameters.Add(new NpgsqlParameter<int> { TypedValue = (int)RegistrationStatus.Approved });
await using var reader = await command.ExecuteReaderAsync(cancellationToken);
```

The [isolated parity test](../tests/StudentCourseRegistration.Tests/RegistrationDashboardTests.cs) runs both queries against the same fixture and compares status counts and credits. Its student has one approved 4-credit course in each of Spring and Fall 2027 plus one Pending and one Denied spring registration. A second student's Pending record affects the administrator summary and is excluded from the first student's results.

LINQ fits the dashboard because its filters, relationships and projections are expressed using the existing EF model and checked by the C# compiler. Raw SQL is useful when a query depends on PostgreSQL-specific syntax or needs explicit control over a measured query plan. It makes joins and aggregates directly visible, with manual result mapping and tighter coupling to SQL identifiers. Parameter binding keeps runtime inputs separate from SQL text in either approach.
