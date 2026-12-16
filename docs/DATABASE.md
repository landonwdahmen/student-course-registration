# Database

The local app uses PostgreSQL on 127.0.0.1:5435 with database `student_registration`. The `20261210161803_InitialIdentity` migration creates the seven Identity tables. The additive `20261210173736_AddAcademicCatalog` migration creates the six academic tables. The additive `20261210183500_AddRegistrations` migration creates the registration table and its indexes. EF Core records each in `__EFMigrationsHistory`. The diagnostic reads `current_database()` without modifying schema or data.

## Academic relationships

| Entity | Relationships and constraints |
|---|---|
| Student | Integer primary key. A required, unique `ApplicationUserId` foreign key links at most one profile to an Identity user. The demo administrator has no profile. |
| Course | Integer primary key and unique course number. Number, name and description are required. Credits must be positive. |
| Semester | Integer primary key and unique term/year pair. Term is Spring, Summer or Fall. Start and end dates use PostgreSQL `date`, and the end cannot precede the start. |
| CourseOffering | Integer primary key. Required course and semester foreign keys with a unique course/semester pair. One course can be offered in multiple terms. |
| CoursePrerequisite | Two required foreign keys to Course. The pair is the primary key, and a check constraint rejects a direct self-reference. |
| CourseCompletion | Required student and course foreign keys form the primary key. The required completion date uses PostgreSQL `date`. |
| Registration | Integer identity primary key. Required Student and CourseOffering foreign keys, with a unique index on the pair. Required status and UTC request timestamp. Nullable UTC decision timestamp and nullable deciding Identity user foreign key. |

Academic foreign keys use restricted deletes to protect related records, including the student profile when deleting an Identity user. Unique and composite keys cover lookups by their leading column. Separate foreign-key indexes cover semester offerings, prerequisite-course lookups and course completions by course. Multi-course prerequisite cycle detection remains outside the current scope.

Registration foreign keys use restricted deletes. Separate indexes cover offering and deciding-user lookups. The status check allows Pending (1), Approved (2), Denied (3), Withdrawn (4) and Dropped (5). PostgreSQL stores both timestamps as `timestamp with time zone`. M5 uses the existing schema. Management forms carry PostgreSQL `xmin`, which the service compares against the loaded version. EF Core also includes it in the update predicate to detect changes committed after the form check. A conflict returns feedback and the redirected view retrieves current data.

The [rehearsal](DEMO.md) uses a separately named database on this same loopback service. Its script applies the existing migrations to the disposable database and uses read-only queries to compare development table contents and registration row versions before and after the run.

The fictional seed writes historical `CourseCompletion` rows dated before Spring 2027. It adds missing rows and leaves existing history intact. The account-to-course mapping is listed in the [demo account reference](DEMO.md#fictional-demo-accounts).

## Registration lifecycle

| From | To | Actor |
|---|---|---|
| Pending | Approved or Denied | Administrator |
| Pending | Withdrawn | Owning student |
| Approved | Dropped | Owning student |
| Denied, Withdrawn or Dropped | Pending | Owning student |

Approved rows represent enrollment. Pending rows represent requests. Prerequisites come from completed `CourseCompletions` dated on or before the current UTC date. Submission, approval and resubmission require an available offering and all direct prerequisites. Administrators may deny any Pending request.

Approval and denial record the deciding Identity user and the UTC decision time. Dropping preserves approval metadata. Resubmission reuses the same student/offering row, updates the UTC request time and clears decision metadata. Standard management actions retain each registration row.

## Development records

The explicit Development command in the [setup guide](../README.md) seeds missing rows in one transaction. It verifies existing demo passwords without rewriting their hashes. Seed identity is based on account, course number, term/year and relationship keys. Repeat runs preserve existing records and fill in missing demo rows.

A complete seed contains four student profiles, eight courses, three semesters, 18 offerings, six prerequisites and nine completions. Fall 2026 has five historical offerings. Spring 2027 has seven and Fall 2027 has six. Completions are course-level history and can predate the offering records in the demo database. The seed leaves registration creation to student submissions.
