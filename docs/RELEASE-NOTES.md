# Student Course Registration release notes

## Version 2.0

**Approved December 16, 2026** for local demonstration and independent technical review. Git tag `v2.0.0` points to commit `a5b34a4`. All 16 [original requirements](REQUIREMENTS.md) remain satisfied.

### What changed

- **Course catalog.** Students can search, filter, sort and request selected courses without reloading the page. With JavaScript disabled, the MVC forms still support these actions. The catalog and course details show prerequisite and registration status.
- **Eligibility.** The catalog explains which courses a student still needs. Only completed courses count toward prerequisites. The [demo account guide](DEMO.md#fictional-demo-accounts) lists each fictional student's academic history before Spring 2027.
- **Registration feedback.** Both the enhanced catalog and standard forms show success and failure counts with a result for each course. If a connection failure leaves a submission unconfirmed, the catalog directs the student to check **My Registrations** and reload before trying again.
- **Dashboards.** Students see registration totals by status and approved credits by semester. Administrators see status totals and a link to pending requests.
- **JSON API.** The [student API](API.md) supports catalog queries, single or batch requests and resubmission with a row version. The MVC and API controllers share the same server-side registration rules.

### Setup and review

Extract the source ZIP and open PowerShell in the folder containing `StudentCourseRegistration.slnx`. Follow the [setup guide](../README.md) for trusted localhost HTTPS and locally generated credentials. Version 2.0 uses the existing PostgreSQL schema, service and local assets. If Version 1.0 is already configured on the same computer, keep its database and local credentials intact. Use the [disposable rehearsal](DEMO.md#version-20-rehearsal) for registration changes.

The [developer guide](LEARNING.md) traces seven application workflows. The [technical comparison](TECHNICAL-COMPARISONS.md) explains the trade-offs between MVC form submissions and Fetch requests.

### Verification and limitations

- Debug and Release each built without warnings or errors and passed all 91 tests. EF Core reported no pending model changes. See the [M8 regression results](TESTING.md#m8-evidence---december-16-2026).
- The [owner rehearsal](TESTING.md#independent-m8-owner-verification---december-16-2026) covered mixed registration results, connection loss, forms with JavaScript disabled, administrator decisions and student withdrawals. Development data matched its baseline after cleanup.
- The configured NuGet sources reported no known vulnerable packages. Certificate revocation checks for Newtonsoft.Json 13.0.4 remain unresolved because the revocation services could not be reached (`NU3018` and `NU3028`). See the [security review](SECURITY-REVIEW.md).
- Availability uses the semester's UTC end date. Each batch accepts up to 20 selections. Eligibility checks cover directly listed prerequisites. The review covered local demonstration only.

## Version 1.0

**Approved December 14, 2026.** Git tag `v1.0.0` points to commit `fb5a156`.

- Students sign in, browse, search and sort semester offerings, review prerequisites and submit individual or batch requests. My Registrations shows enrolled courses, pending requests and past records. Students can add courses, drop enrollment, withdraw pending requests and resubmit eligible inactive requests.
- Administrators filter requests, review prerequisite completion and approve or deny pending requests. Database constraints prevent duplicate registrations, and row versions protect against conflicting updates.
- Version 1.0 uses ASP.NET Core MVC and Razor on .NET 10, ASP.NET Core Identity, EF Core with Npgsql, PostgreSQL 16.16 and local Bootstrap CSS. The xUnit suite includes PostgreSQL-backed integration tests.
- The release review adds keyboard navigation and focus improvements, consistent status labels, readable UTC timestamps and full batch feedback stored server-side. The demonstration script creates and removes an isolated rehearsal database.
- All 16 assignment requirements map to implementation and verification. Debug and Release built without warnings. The xUnit suite passed all 85 cases with no failures or skips. [Testing evidence](TESTING.md#m6-evidence---december-11-2026)

The supported release target is the local demo. Semester availability uses the UTC end date, batches are limited to 20 selections and prerequisite checks use directly listed courses. Registration rows retain current state and decision metadata. Newtonsoft.Json timestamp revocation status remains unconfirmed because its revocation service could not be reached. [Security review](SECURITY-REVIEW.md)
