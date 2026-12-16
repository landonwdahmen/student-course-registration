# Learn the application

- [Projects and startup](#projects-and-startup)
- [C# and object-oriented design](#c-and-object-oriented-design)
- [Relational data, EF Core and SQL](#relational-data-ef-core-and-sql)
- [Registration rules and security](#registration-rules-and-security)
- [Walk through seven requests](#walk-through-seven-requests)
- [Version 1.0 and Version 2.0](#version-10-and-version-20)
- [Testing and local infrastructure](#testing-and-local-infrastructure)

## Projects and startup

[StudentCourseRegistration.slnx](../StudentCourseRegistration.slnx) contains one ASP.NET Core web project and one xUnit test project. In the web project, `Controllers` receive requests, `Views` hold Razor templates, `Models` holds entities and input/output types, `Services` implements application rules, `Data` maps and seeds the database and `wwwroot` holds local CSS, JavaScript and images. The [architecture overview](ARCHITECTURE.md) maps the main entry points.

[Program.cs](../src/StudentCourseRegistration.Web/Program.cs) creates a builder, registers services and builds the host. Middleware then runs in order. HTTPS redirection can end an HTTP request early. Routing chooses the endpoint. Authentication reads the Identity cookie and establishes the current principal. Authorization evaluates the endpoint's role requirement. Session supports temporary feedback across a redirect. MVC binds request values and runs filters before the action. The action calls services, then returns a view, redirect or JSON. The browser renders the HTML and can request local assets.

In MVC, the controller coordinates the request, the model supplies data and the Razor view renders HTML. [The shared layout](../src/StudentCourseRegistration.Web/Views/Shared/_Layout.cshtml) wraps individual views with the navigation. [CatalogQuery](../src/StudentCourseRegistration.Web/Models/CatalogViewModels.cs) holds search, semester and sort selections from the URL. [CatalogViewModel](../src/StudentCourseRegistration.Web/Models/CatalogViewModels.cs) carries the result groups to the view.

## C# and object-oriented design

| Concept | Where to see it |
|---|---|
| Class and object | [Course](../src/StudentCourseRegistration.Web/Models/Course.cs) defines the fields of a course. A `new Course { Number = "CSC 150", Name = "Computer Science I", Credits = 4 }` is one object created from it. |
| Encapsulation | [RegistrationService](../src/StudentCourseRegistration.Web/Services/RegistrationService.cs) keeps its eligibility and save helpers private. Controllers call public operations such as `RequestAsync` and `DecideAsync`. The entity itself exposes settable properties, so state transition rules live in the service. |
| Abstraction | [ICourseCatalog](../src/StudentCourseRegistration.Web/Services/ICourseCatalog.cs) exposes browse and detail operations without requiring controllers to know how EF builds the queries. |
| Inheritance | [ApplicationUser](../src/StudentCourseRegistration.Web/Models/ApplicationUser.cs) inherits Identity's account fields and [ApplicationDbContext](../src/StudentCourseRegistration.Web/Data/ApplicationDbContext.cs) inherits Identity's EF mappings and adds the academic model. |
| Polymorphism | A controller returns `IActionResult`, which MVC can execute as a view result, redirect or error response. The PostgreSQL tests also replace `TimeProvider.System` with a subclass whose `GetUtcNow` returns a fixed time. |

Dependency injection lets components declare what they need in a constructor. For example, `builder.Services.AddScoped<ICourseCatalog, CourseCatalog>();` tells the container which concrete object to supply to either catalog controller. Scoped services share a context during a request. `RegistrationService` and `RegistrationDashboard` are injected directly by their concrete types. EF Core's context and the application services are sufficient for the current design. There is no custom generic repository, message bus or separate frontend.

## Relational data, EF Core and SQL

A primary key identifies a row. A foreign key references a row in another table. In this app, `CourseOffering.CourseId` points to `Course.Id` and `SemesterId` points to a semester. The same course can therefore run in several terms. A unique index on `(StudentId, CourseOfferingId)` allows only one registration row per student and offering. `CourseCompletion` uses the pair `(StudentId, CourseId)` as its primary key. `CoursePrerequisite` uses two foreign keys to the course table, one for each side of the relationship. [Entity and lifecycle reference](DATABASE.md)

EF Core maps C# objects to PostgreSQL rows. A `DbContext` exposes queryable sets and tracks changes to entities so `SaveChangesAsync` can write them. A migration records a schema change. The model snapshot lets EF compare the current model to the latest migration. The seed adds fictional rows after the migrations create the tables.

In [CourseCatalog.BrowseAsync](../src/StudentCourseRegistration.Web/Services/CourseCatalog.cs), LINQ operations build a database query. EF translates filters, sorting and projection to PostgreSQL. `ToListAsync` executes the query. The service groups the returned rows into semester sections in memory. A SQL query joining those same offering, course and semester rows could look like this:

```sql
SELECT s."Year", c."Number", c."Name", o."Id" AS offering_id
FROM "CourseOfferings" AS o
JOIN "Courses" AS c ON c."Id" = o."CourseId"
JOIN "Semesters" AS s ON s."Id" = o."SemesterId"
WHERE s."Year" = 2027
ORDER BY s."StartsOn", c."Number";
```

Each `JOIN` matches a foreign key to its referenced primary key. A prerequisite review must keep required courses even when the student has no matching completion, so a similar SQL report uses a `LEFT JOIN`:

```sql
SELECT needed."Number", completed."CompletedOn"
FROM "CoursePrerequisites" AS requirement
JOIN "Courses" AS course ON course."Id" = requirement."CourseId"
JOIN "Courses" AS needed ON needed."Id" = requirement."PrerequisiteCourseId"
LEFT JOIN "CourseCompletions" AS completed
  ON completed."CourseId" = needed."Id" AND completed."StudentId" = @student_id
WHERE course."Number" = 'CSC 410';
```

Pass `@student_id` as a database parameter in application code. A missing match produces a null date. The actual review projects the prerequisite and completion rows with EF and evaluates the dates in the service. [Technical comparisons](TECHNICAL-COMPARISONS.md)

## Registration rules and security

- An offering is available through its semester's UTC end date. The service checks each directly listed prerequisite against the current student's completion records dated on or before today in UTC. A request, an approved registration or another selected offering in the same batch cannot supply a completion.
- A new request becomes Pending. An administrator can approve or deny it. Approval also checks current eligibility. The owning student can withdraw Pending or drop Approved. Eligible Denied, Withdrawn and Dropped rows can be resubmitted as Pending. [Lifecycle table](DATABASE.md#registration-lifecycle)
- The service deduplicates offering IDs and reports an outcome for each distinct selection. Independent saves let eligible selections succeed in a mixed batch. PostgreSQL's unique index prevents duplicate inserts when two submissions pass the initial check at the same time.
- A form sends the version it displayed. The service compares it with the current version before editing, and EF includes the original PostgreSQL `xmin` row version in the UPDATE. If a competing write wins after the service's check, the UPDATE affects zero rows and EF raises a concurrency exception. The service asks the user to review the current state.
- Authentication establishes who signed in. Authorization checks what that identity can do. Controller roles protect endpoint access, and the service resolves ownership from the authenticated Identity user ID. The browser cannot choose a student ID. The administrator review is deliberately role-restricted.
- Both forms and JSON writes require antiforgery validation. Razor emits a token field, and Fetch sends that token in the `RequestVerificationToken` header. The framework checks it against the antiforgery cookie and signed-in identity. HTTPS protects cookies in transit. Razor encodes values, and the catalog script uses `textContent` for response strings. [Security review](SECURITY-REVIEW.md)

## Walk through seven requests

Use the [disposable demo](DEMO.md#rehearse-in-a-disposable-database) for these steps. Keep the account passwords in the local ignored file.

### 1. A student signs in

1. Open [Login.cshtml](../src/StudentCourseRegistration.Web/Views/Account/Login.cshtml) and trace the form to [AccountController.Login](../src/StudentCourseRegistration.Web/Controllers/AccountController.cs).
2. Sign in as `student1`. The POST binds the login model and asks Identity's sign-in manager to validate the input and issue a cookie.
3. Follow the redirect to the student dashboard. Subsequent requests use the authentication cookie. A student directly visiting the administrator dashboard is denied by authorization.

### 2. Search and sort the catalog

1. Open the [catalog view](../src/StudentCourseRegistration.Web/Views/CourseCatalog/Index.cshtml), choose Fall 2027, search for `software` and sort by course name descending.
2. Follow the values into `BrowseAsync` in [CourseCatalog.cs](../src/StudentCourseRegistration.Web/Services/CourseCatalog.cs). Expect CSC 350 followed by CSC 410 under Fall 2027.
3. Open CSC 410, then return through **Back to course catalog**. The link carries the filter values. With JavaScript disabled, **Apply** sends a standard query-string GET to [CourseCatalogController.Index](../src/StudentCourseRegistration.Web/Controllers/CourseCatalogController.cs).

### 3. Request a course successfully

1. As `student1`, find Spring 2027 CSC 150 and open its details. The single-course form posts the offering ID to `CourseCatalogController.RequestRegistration`.
2. `RegistrationService.RequestAsync` resolves the student, checks the offering, sees no prerequisites and saves the Pending row.
3. The action stores outcomes in TempData and redirects to the catalog. Refreshing repeats the GET. **My Registrations** shows the request awaiting review.

### 4. See a missing-prerequisite failure

1. Open Spring 2027 CSC 250. Its prerequisite indicator shows CSC 150 is missing despite the Pending request.
2. Submit CSC 250. The service checks `CourseCompletions`, finds no qualifying CSC 150 row and returns a failed outcome with the missing number.
3. Confirm My Registrations contains no CSC 250 request. In another disposable session, use [the demo account table](DEMO.md#fictional-demo-accounts) to compare CSC 410 indicators.

### 5. Approve the request as an administrator

1. Sign in as `admin`, filter the queue to Pending, and open the CSC 150 request. [RegistrationRequestsController](../src/StudentCourseRegistration.Web/Controllers/RegistrationRequestsController.cs) loads the detail and posts the decision.
2. `DecideAsync` checks the administrator, status, submitted version and current eligibility. It saves Approved with the decision time and account.
3. Check the Approved filter. The student dashboard's approved course count and Spring 2027 credits reflect the same row.

### 6. Drop an approved course as the student

1. Sign in again as `student1` and open **My Registrations**. Select the approved course to drop and confirm.
2. [MyRegistrationsController](../src/StudentCourseRegistration.Web/Controllers/MyRegistrationsController.cs) calls `ManageAsync`. The service loads only owned rows and checks the version and allowed state before saving Dropped.
3. The course moves to past registrations. The approved credit count for the semester decreases.

### 7. Follow a Fetch request and JSON response

1. Open the browser Network panel, select **Fetch/XHR** and apply a catalog filter. [course-catalog.js](../src/StudentCourseRegistration.Web/wwwroot/js/course-catalog.js) intercepts the form and calls `GET /api/course-offerings`. [CatalogApiController](../src/StudentCourseRegistration.Web/Controllers/CatalogApiController.cs) returns the normalized filters and grouped offerings.
2. Select an unrequested course and submit. The script sends `POST /api/registrations` as JSON. For instance, `{"offeringIds":[42]}` asks for offering 42 if it exists. [JSON DTOs](../src/StudentCourseRegistration.Web/Models/CatalogApiDtos.cs) constrain the shape of allowed data.
3. [RegistrationsApiController](../src/StudentCourseRegistration.Web/Controllers/RegistrationsApiController.cs) delegates to the shared service. An HTTP 200 contains business outcomes such as `{"offeringId":42,"succeeded":true,"status":"Pending","message":"Request submitted"}` inside the `outcomes` array. The displayed message in a real response includes the course and semester.
4. The script updates the visible results and reports success and failure counts. A GET should read data without mutating it. POST requests submit changes. HTTP 400 indicates an invalid request, 401 a missing or expired sign-in, 403 an unauthorized role and 415 an unsupported content type. On an unconfirmed POST, check **My Registrations** and reload before submitting again. [API contract](API.md)

## Version 1.0 and Version 2.0

| Version | Benefits | Trade-offs |
|---|---|---|
| 1.0 | Server-rendered MVC, ordinary links and form posts, straightforward request traces and minimal JavaScript. | Filters and submissions reload the full page. |
| 2.0 | Same-origin JSON lets the catalog update in place, with eligibility indicators and database-backed dashboard metrics. Standard MVC forms still work with scripts disabled. | Two presentation paths need consistency, and Fetch adds request ordering, focus management and ambiguous connection-loss handling. |

Both versions use the relational academic model, Identity and the server-side registration rules. Version 2.0's MVC and API paths share the same catalog and registration services. Only catalog filtering and selected-course requests are enhanced in the browser. Details, administrator decisions and registration management still use MVC forms.

## Testing and local infrastructure

[xUnit](../tests/StudentCourseRegistration.Tests/StudentCourseRegistration.Tests.csproj) runs single-case facts and parameterized theories. [HomePageTests](../tests/StudentCourseRegistration.Tests/HomePageTests.cs) uses `WebApplicationFactory<Program>` to exercise the real ASP.NET Core pipeline in memory. [PostgresAuthFixture](../tests/StudentCourseRegistration.Tests/PostgresAuthFixture.cs) supplies real PostgreSQL behavior by creating a uniquely named database, applying migrations, generating test credentials and dropping that database on teardown. State-changing registration tests use separate students. The concurrency tests synchronize competing writes so the PostgreSQL unique index or row version must resolve the race. Retain separate browser checks for JavaScript execution, layout and trusted HTTPS.

[Compose](../compose.yaml) runs just PostgreSQL for this application. A local named volume persists database state when the container stops, and loopback port 5435 connects the host web process to it. The HTTPS development certificate belongs to the host web process. The offline walkthrough uses restored packages, an existing database image and local static assets. [Verification commands](TESTING.md) · [Demo rehearsal](DEMO.md)
