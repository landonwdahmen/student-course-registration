# Database

The local app uses PostgreSQL on 127.0.0.1:5435 with database student_registration. The `20261210161803_InitialIdentity` migration creates seven Identity tables for users, roles, user-role memberships, claims, external logins and tokens. EF Core records it in `__EFMigrationsHistory`. Passwords are stored as Identity hashes. The diagnostic reads `current_database()` without modifying schema or data.

Development accounts come from the explicit seed command in the [setup guide](../README.md). The authentication tests create a disposable database, apply the same migration and seed independent test users. The development database contains Identity data only.

## Proposed relationships for later review

- ApplicationUser holds Identity credentials and role memberships. A future Student entity will describe the academic record for a student account. Administrators need no student record.
- Course describes a reusable catalog entry. CourseOffering links a Course to a Semester so one course can run in multiple terms.
- CoursePrerequisite links a Course to another required Course. CourseCompletion links a Student to a completed Course. Initially seed student accounts and historical completions.
- Registration links a Student to a CourseOffering. Proposed states are Pending, Approved, Denied, Withdrawn and Dropped. Confirm allowed transitions and reapplication rules before implementation.

Check prerequisites against completed courses on the server before creating requests. Enforce role and transition checks on the server as well. These are design notes only.
