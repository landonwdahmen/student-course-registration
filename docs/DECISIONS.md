# M8 decisions

- Use the existing per-offering messages in both catalog paths. The enhanced catalog derives its counts from the JSON outcomes and moves keyboard focus to the result heading. MVC renders the same summary on its redirected GET.
- A disconnected POST can already have committed some of its writes. Require a full catalog reload after an unconfirmed response and give the student a link to inspect the saved registrations. Search stays available because its GET reads data.
- Keep the academic seed, schema and Compose resources intact. Document the current fictional histories and verify changes using disposable databases. Keep installation commands relative to the extracted root and use the scripts' existing `$PSScriptRoot` paths.

# M1 decisions

- Use the SDK's XML .slnx format for a readable list of projects. global.json selects SDK 10.0.404 with latestPatch, allowing servicing updates within 10.0.4xx. No SDK or runtime changes.
- Keep the requested postgres:16.15 image for the loopback-only M1 check with an empty database. [PostgreSQL advisories](https://www.postgresql.org/support/security/16/) list server fixes in 16.16, including CVE-2026-116332. Recommend testing and moving to [16.16](https://www.postgresql.org/support/versioning/) before loading data or expanding access. Isolation reduces exposure and does not fix these vulnerabilities.
- Compose's initial registration user is a local database superuser. Use a separate least-privilege role before deploying. The local password is plaintext in the ignored .env and visible to Docker administrators. The image initializes credentials only on an empty volume. Retain .env across restarts.
- Use MVC with Razor and local assets for offline use. Keep the database diagnostic separate so HTTP tests can run without a database. Defer Identity, migrations, GitHub setup and CI to later work.
- EF Core, Relational, Design and the local CLI use 10.0.16. [Npgsql provider 10.0.4](https://www.nuget.org/packages/Npgsql.EntityFrameworkCore.PostgreSQL/10.0.4) allows EF 10.0.15 up to but excluding 11. Its minimum created a 10.0.15 versus 10.0.16 Relational assembly conflict in tests because Design is private. Referencing Relational directly propagates the selected version to both projects.
- MVC Testing matches the installed ASP.NET Core 10.0.15 runtime. Use the compatible cached Test SDK 18.8.1 and Visual Studio adapter 3.1.5 with xUnit 2.9.3. Bootstrap 5.3.3 CSS comes from the SDK template. No Bootstrap JavaScript components are needed.

## Infrastructure update - December 10, 2026

- Updated Docker Desktop to 4.102.0, Docker Engine to 29.10.1 and Docker Compose to 5.8.1.
- Upgraded PostgreSQL from 16.15 to 16.16 before introducing Identity tables or student data.
- Retained the existing database volume, credentials, network configuration and port binding.
- Preserved all unrelated project containers, images and volumes.
- The PostgreSQL patch recommendation from M1 is resolved.
- The NuGet certificate revocation verification warning remains outstanding.

## M2 decisions

- Pin Microsoft.AspNetCore.Identity.EntityFrameworkCore to 10.0.16. It matches EF Core Relational 10.0.16 and resolves Identity Core and Stores at 10.0.16. The selected Identity package includes the fix for [CVE-2026-136581](https://github.com/advisories/GHSA-47j5-f64q-w7xc), which concerns passkey processing. M2 exposes username/password authentication.
- Apply the Identity migration explicitly and run demo seeding as a separate Development command. Keep generated demo passwords in ignored local configuration and use a transaction for role and user setup. Existing demo passwords are verified on repeat runs.
- Give the integration suite a fresh PostgreSQL database for every run. The fixture removes only the temporary database it created and does not run migrations against the development database.

## M3 decisions

- Keep course descriptions and prerequisite definitions on reusable course records. Use offerings for term-specific catalog entries and completions for course-level student history.
- Treat a semester with offerings as available through its end date, using the current UTC date. Dates in the fictional dataset make Fall 2026 historical as of December 10, 2026.
- Sort semester groups by start date, with semester ID as the tie-breaker. Number and name sorts keep semesters in chronological order. Semester sorts use ascending course number inside each group. Name ties use ascending course number. Text order follows the PostgreSQL database collation.
- Use PostgreSQL `ILIKE` for literal, case-insensitive substring matches and escape pattern characters. Cap searches at 120 characters and fall back to all available semesters and ascending course number when those selections are invalid.
- Keep the existing explicit Development seed command. A transaction-scoped PostgreSQL lock serializes reruns, and the seed inserts missing rows while preserving existing values.

## M4 decisions

- Use the catalog's semester end-date policy for submission. Compare that date and completion dates to the UTC date from TimeProvider. Every directly listed prerequisite requires its own eligible completion record. Existing registrations and courses selected in the same batch leave completion history unchanged.
- Accept up to 20 submitted IDs and process each distinct offering once in submission order. Return early for empty, oversized or malformed forms. Allow selection of courses with missing prerequisites so a mixed submission can show which specific courses succeeded and which prerequisites are missing.
- Keep one row per student and offering for the lifetime of the registration. Persist eligible requests independently as Pending, catch only the named student/offering unique-index violation, and let unrelated database failures surface. Later resubmission can revalidate and update the existing row when those transitions are defined. PostgreSQL `xmin` protects future state changes from stale writes.

## M5 decisions

- Reuse RegistrationService and the M4 schema. Keep request creation by offering ID and use a separate versioned resubmission from course details. This prevents a replayed new-request form from reopening a registration.
- Bind each action to a specific transition and enforce its allowed source status, student ownership or administrator role. Check the submitted `xmin` before deciding and handle EF optimistic concurrency conflicts during persistence. Save each student selection independently.
- Use the registration row for current status and decision metadata. Keep the prior approval on a drop and clear the decision on resubmission. See the [registration lifecycle](DATABASE.md#registration-lifecycle).

## M6 decisions

- Store redirect feedback in in-memory session-backed TempData. A small secure session cookie replaces the potentially multi-cookie result payload while preserving POST/redirect/GET and independent row saves. The deployment target remains one local app process.
- Use existing migrations for the rehearsal, with an independent database and read-only development fingerprints. Keep local CSS, system fonts and small progressive JavaScript enhancements.
- Keep the PostgreSQL 16.16 image already installed. Upstream lists 16.16 as the supported current minor version for PostgreSQL 16 on December 11, 2026. Its notes include security fixes and post-upgrade index guidance. The project moved to this version before creating the application schema. This check covers PostgreSQL upstream advisories. [Version policy](https://www.postgresql.org/support/versioning/) [16.16 release notes](https://www.postgresql.org/docs/release/16.16/)
- Keep the existing package versions after an audited restore and direct/transitive check. The Newtonsoft.Json 13.0.4 package verification exited 0 with a warning about the author timestamp revocation endpoint. Keep the warning open. See [M6 verification](TESTING.md#m6-evidence---december-11-2026).

## M7 decisions

- Use `[ApiController]` and explicit DTOs beside MVC. Retain Identity cookies, role authorization, and the global antiforgery filter. Send the catalog request token in a header for JSON POSTs. The API uses generic Problem Details for unexpected errors and returns the platform's API challenge and forbid statuses.
- Return HTTP 200 for a processed batch and describe each distinct offering's result in JSON. New requests and versioned resubmissions use separate actions to preserve the lifecycle and replay protection. Details, student registration management and administrator decisions continue through Razor forms.
- Enhance the catalog with one local script. Abort superseded searches, preserve filtered links, render messages as text, and give the student a way to verify an ambiguous write before retrying. Keep the rendered Razor forms usable with scripts disabled.
- Use one grouped query per dashboard. Student approval and pending counts span all semesters, and credits count only currently Approved offerings within each named semester. Administrator counts span all registrations. Verify the parameterized SQL example on the isolated fixture and use LINQ in production.
