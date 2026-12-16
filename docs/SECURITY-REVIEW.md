# Version 1.0 source security review

The review covers the MVC controllers, Identity configuration, registration services, Razor and local JavaScript, EF model and migrations, and local scripts. Findings concern the single-process, loopback demo and assignment release.

| Severity | Finding | Correction and evidence |
|---|---|---|
| Moderate | Cookie-backed TempData serializes every outcome in a registration batch. A 20-item batch with long prerequisite lists can exceed a single cookie and require several chunks. Browser and header limits make lost feedback possible after a database write. | Session-backed TempData carries no outcome text in cookies. The 20-item PostgreSQL regression verifies one secure, HTTP-only session cookie under 512 bytes, every outcome on the redirect and consumption after the first display. The same provider covers drops and withdrawals. A separate regression checks unread feedback on account switch. |
| Low | Student catalog, registration management and administrator request pages lacked explicit no-store directives despite showing account-specific state. The antiforgery cookie used the framework's default transport policy. | The three controllers now disallow caching, and the antiforgery cookie requires HTTPS. Identity already requires HTTPS. Trusted HTTPS and the authentication and antiforgery suite exercise the resulting pipeline. |

## Controls reviewed

- **Authentication and authorization.** Identity hashes and verifies passwords, uses generic login failure text, tracks failed attempts for lockout and issues nonpersistent sign-in cookies. The login redirect checks for a local URL. Logout uses an authorized POST with antiforgery validation. Student and administrator controllers enforce role policies. The service resolves student ownership from the Identity user ID and rechecks administrator membership on decisions.
- **Requests and rendering.** A global antiforgery filter validates unsafe requests. POST actions bind narrow input models or simple values and check model state. Registration selections are validated and capped at 20. EF uses query parameters for inputs, including literal catalog search. The SQL used by the connectivity check and seeding lock is constant. Razor encodes rendered data. The local JavaScript updates selection text through `textContent`, toggles button state and invokes confirmation dialogs.
- **Integrity and concurrency.** PostgreSQL enforces relationships, uniqueness and check constraints. The service requires distinct student/offering rows, current direct prerequisite completions and available terms when submitting, resubmitting or approving. It handles allowed transitions, scoped selections, stale browser versions and database write conflicts. Independent row saves allow partial success.
- **Errors and credentials.** Production uses HSTS and a generic error view with a request ID. Development seeding exits outside Development, database access binds to loopback, and credentials stay in ignored local files. EF sensitive-data logging is disabled. The local superuser credential is readable by Docker administrators.

## Limits

- In-memory feedback expires on app restart or session expiry. Overlapping requests in a single browser session can still overwrite ephemeral feedback. PostgreSQL uniqueness and row versions govern the saved registrations.
- Availability follows semester end dates and prerequisite checks cover the explicitly listed courses. There are no user-facing edits to academic records. Length limits, database constraints and service transitions govern current flows. The schema retains current state and decision metadata, with no separate audit history.
- The Development diagnostic and seeder assume trusted local operators. A public deployment requires a least-privilege database role and review of production hosting, logging and operational controls. The source review and regression tests cover the local release. An image-layer scan, full penetration test and production certification are outside this evidence. See [dependency results](TESTING.md#m6-evidence---december-11-2026).

## Version 2.0 review

The JSON endpoints use the existing Student role and secure Identity cookie, a narrow request DTO, antiforgery validation and student-scoped service queries. Personalized responses use `Cache-Control: no-store`. The enhanced catalog displays response strings as text and locks the write control after an unconfirmed POST until a full reload. The mixed-registration regression compares MVC and API outcomes and verifies that individual registration status belongs to the authenticated student. [M8 verification and NuGet findings](TESTING.md#m8-evidence---december-16-2026)
