# Architecture

StudentCourseRegistration.slnx groups a deployable MVC application and an xUnit project. Only the tests reference the web project.

A browser request passes through Kestrel, HTTPS redirection and endpoint routing. Static assets are mapped from wwwroot. For /, MVC chooses HomeController.Index, resolves Views/Home/Index.cshtml and renders it inside Views/Shared/_Layout.cshtml. The page has no database dependency. Production uses HSTS and a separate error view.

Program.cs registers ApplicationDbContext as a scoped Identity and academic context using EF Core and Npgsql. Its connection configuration is read when the context is requested. The --check-db command issues a read-only query before starting any listener. In Development, --seed-demo uses Identity managers and EF Core to initialize fictional accounts, roles and academic data in one transaction.

AccountController handles the shared login form and signs users in and out through Identity. MVC validates antiforgery tokens on unsafe requests. Identity and antiforgery cookies require HTTPS. Role authorization protects the dashboards, catalog, My Registrations and administrator request screens. The login action accepts local return URLs and uses the role dashboard otherwise. Account changes clear temporary feedback, and the protected pages prohibit response caching.

CourseCatalogController handles student-only MVC requests for browsing, details and registration. The scoped ICourseCatalog service queries PostgreSQL using no-tracking projections. Browse loads semester options and filtered, ordered rows with prerequisites. Details uses the offering ID to show the course description, offering dates and prerequisite names. The controller also asks RegistrationService for the signed-in student's eligibility and existing status for the displayed offerings.

CourseCatalogController submits new requests by offering ID. An inactive registration can be resubmitted from course details with its current version. MyRegistrationsController lists the student's records and submits versioned selections for one or more drops or withdrawals. RegistrationRequestsController lists requests by status and semester, displays prerequisite completion and handles individual decisions. Each controller gets the acting user ID from the Identity principal. RegistrationService checks student ownership and confirms the deciding user's Administrator membership.

State changes use POST and redirect back to the catalog, registration list or request details. MVC stores TempData in in-memory session storage so the browser only carries an opaque, secure session cookie. The service processes each selection independently so another selection's failure preserves a successful change. JavaScript manages selection counts, disables empty batch actions and asks for confirmation. The server validates every submission.

## Version 2.0 additions

The Razor routes above are the Version 1.0 workflow. M7 adds attribute-routed API controllers in the same app. `CatalogApiController` projects the existing catalog and registration options into JSON. `RegistrationsApiController` binds and validates DTOs, gets the account ID from Identity, and delegates creation and versioned resubmission to `RegistrationService`. Both write paths enforce the same eligibility and persistence rules. [API contract](API.md)

The catalog renders filters and a registration form before JavaScript loads. `course-catalog.js` intercepts catalog forms, sends same-origin Fetch requests, renders JSON with DOM APIs and updates Pending statuses from successful outcomes. An abort signal and current-request check prevent superseded searches from replacing newer results. Details links keep the effective filters, and browser Back restores the previous URL.

`RegistrationDashboard` aggregates registration records in SQL using EF Core LINQ. The student query scopes ownership by account ID and returns status counts and approved credits by semester. The administrator query counts all records by current status. The Razor dashboards keep their existing navigation.

The Fetch client summarizes outcomes using the same success and failure counts and service messages as Razor feedback. A new search replaces filtered results and clears the previous batch summary. A disconnected or interrupted write keeps registration submission disabled until the catalog reloads. The My Registrations link lets the student check what persisted first.
