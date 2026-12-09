# Database

M1 uses PostgreSQL on 127.0.0.1:5435 with database student_registration. The empty ApplicationDbContext has no domain sets or migrations. The diagnostic reads current_database() without modifying schema or data.

## Proposed relationships for later review

- ApplicationUser will hold Identity credentials and roles. Student will describe the academic record for a student account. Administrators need no student record.
- Course describes a reusable catalog entry. CourseOffering links a Course to a Semester so one course can run in multiple terms.
- CoursePrerequisite links a Course to another required Course. CourseCompletion links a Student to a completed Course. Initially seed student accounts and historical completions.
- Registration links a Student to a CourseOffering. Proposed states are Pending, Approved, Denied, Withdrawn and Dropped. Confirm allowed transitions and reapplication rules before implementation.

Check prerequisites against completed courses on the server before creating requests. Enforce role and transition checks on the server as well. These are design notes only.
