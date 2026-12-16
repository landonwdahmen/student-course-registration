# Student Course Registration 1.0

Prepared for owner review on December 11, 2026. Version 1.0 was reviewed and accepted by the owner on December 14, 2026.

- Students sign in, browse, search and sort semester offerings, review prerequisites and submit individual or batch requests. My Registrations shows enrolled courses, pending requests and past records. Students can add courses, drop enrollment, withdraw pending requests and resubmit eligible inactive requests.
- Administrators filter requests, review prerequisite completion and approve or deny pending requests. Database constraints and row versions protect duplicates and concurrent updates.
- Version 1.0 uses ASP.NET Core MVC and Razor on .NET 10, ASP.NET Core Identity, EF Core with Npgsql, PostgreSQL 16.16 and local Bootstrap CSS. The xUnit suite includes PostgreSQL-backed integration tests.
- The release review adds keyboard navigation and focus improvements, consistent status labels, readable UTC timestamps and full batch feedback stored server-side. The demonstration script creates and removes an isolated rehearsal database.
- All 16 assignment requirements map to implementation and verification. Debug and Release built without warnings. The xUnit suite passed all 85 cases with no failures or skips. [Testing evidence](TESTING.md#m6-evidence---december-11-2026)

The supported release target is the local demo. Semester availability uses the UTC end date, batches are limited to 20 selections and prerequisite checks use directly listed courses. Registration rows retain current state and decision metadata. Newtonsoft.Json timestamp revocation status remains unconfirmed because its revocation service could not be reached. [Security review](SECURITY-REVIEW.md)

## Version 2.0 candidate under owner review

- Student API for filtered course offerings, individual or batch registration and versioned resubmission. Responses use explicit JSON DTOs and per-offering results. [API contract](API.md)
- The course catalog applies filters and submits selected courses without a page reload. MVC forms remain available with scripts disabled. The catalog and course details show prerequisite and current registration status.
- Dashboards summarize real registration data. Students see their status totals and approved credits by semester. Administrators see status totals and a link to the Pending queue.
- The existing schema, PostgreSQL service and local assets support the candidate. The accepted Version 1.0 release remains at `v1.0.0`. [Testing](TESTING.md#m7-evidence---december-14-2026)
