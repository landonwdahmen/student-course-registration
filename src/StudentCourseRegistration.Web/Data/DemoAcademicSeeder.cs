using Microsoft.EntityFrameworkCore;
using StudentCourseRegistration.Web.Models;

namespace StudentCourseRegistration.Web.Data;

/// <summary>Adds the fictional catalog and historical course completions without duplicating existing academic rows.</summary>
internal static class DemoAcademicSeeder
{
    public static async Task SeedAsync(ApplicationDbContext db, IReadOnlyDictionary<string, string> studentUserIds)
    {
        Course[] demoCourses =
        [
            new() { Number = "CSC 150", Name = "Computer Science I", Credits = 4,
                Description = "Write and test introductory programs using variables, loops, functions and collections." },
            new() { Number = "CSC 250", Name = "Computer Science II", Credits = 4,
                Description = "Build object-oriented programs and practice recursion, debugging and unit testing." },
            new() { Number = "CSC 300", Name = "Data Structures", Credits = 3,
                Description = "Implement lists, trees, heaps and graphs and analyze the cost of common operations." },
            new() { Number = "CSC 320", Name = "Database Management Systems", Credits = 3,
                Description = "Design relational schemas, write SQL queries and study transactions and indexes." },
            new() { Number = "CSC 350", Name = "Software Engineering", Credits = 3,
                Description = "Develop a team project using requirements, version control, testing and code review." },
            new() { Number = "CSC 410", Name = "Advanced Software Development", Credits = 3,
                Description = "Design and deliver a database-backed application with automated tests and iterative feedback." },
            new() { Number = "MATH 123", Name = "Calculus I", Credits = 4,
                Description = "Use limits, derivatives and integrals to model and solve problems in science and mathematics." },
            new() { Number = "ENGL 101", Name = "Composition I", Credits = 3,
                Description = "Practice academic writing through research, drafting, peer review and revision." }
        ];

        var terms = new (Semester Semester, string[] Offerings)[]
        {
            (new() { Term = AcademicTerm.Fall, Year = 2026, StartsOn = new(2026, 8, 24), EndsOn = new(2026, 12, 4) },
                ["CSC 150", "CSC 250", "CSC 320", "CSC 350", "ENGL 101"]),
            (new() { Term = AcademicTerm.Spring, Year = 2027, StartsOn = new(2027, 1, 11), EndsOn = new(2027, 5, 7) },
                ["CSC 150", "CSC 250", "CSC 300", "CSC 320", "CSC 410", "MATH 123", "ENGL 101"]),
            (new() { Term = AcademicTerm.Fall, Year = 2027, StartsOn = new(2027, 8, 23), EndsOn = new(2027, 12, 10) },
                ["CSC 150", "CSC 250", "CSC 300", "CSC 350", "CSC 410", "MATH 123"])
        };

        var courseNumbers = demoCourses.Select(c => c.Number).ToArray();
        var courses = await db.Courses.Where(c => courseNumbers.Contains(c.Number)).ToDictionaryAsync(c => c.Number);
        foreach (var course in demoCourses)
        {
            if (courses.TryAdd(course.Number, course))
                db.Courses.Add(course);
        }

        var years = terms.Select(t => t.Semester.Year).Distinct().ToArray();
        var semesters = await db.Semesters.Where(s => years.Contains(s.Year)).ToDictionaryAsync(s => (s.Term, s.Year));
        foreach (var (semester, _) in terms)
        {
            if (semesters.TryAdd((semester.Term, semester.Year), semester))
                db.Semesters.Add(semester);
        }

        var userIds = studentUserIds.Values.ToArray();
        var students = await db.Students.Where(s => userIds.Contains(s.ApplicationUserId))
            .ToDictionaryAsync(s => s.ApplicationUserId);
        foreach (var userId in userIds)
        {
            var student = new Student { ApplicationUserId = userId };
            if (students.TryAdd(userId, student))
                db.Students.Add(student);
        }

        await db.SaveChangesAsync();

        var semesterIds = terms.Select(t => semesters[(t.Semester.Term, t.Semester.Year)].Id).ToArray();
        var offerings = (await db.CourseOfferings.Where(o => semesterIds.Contains(o.SemesterId))
            .Select(o => new { o.CourseId, o.SemesterId }).ToListAsync())
            .Select(o => (o.CourseId, o.SemesterId)).ToHashSet();
        foreach (var (term, numbers) in terms)
        {
            var semesterId = semesters[(term.Term, term.Year)].Id;
            foreach (var number in numbers)
            {
                var courseId = courses[number].Id;
                if (offerings.Add((courseId, semesterId)))
                    db.CourseOfferings.Add(new CourseOffering { CourseId = courseId, SemesterId = semesterId });
            }
        }

        (string Course, string Prerequisite)[] requiredCourses =
        [
            ("CSC 250", "CSC 150"), ("CSC 300", "CSC 250"), ("CSC 320", "CSC 250"),
            ("CSC 350", "CSC 250"), ("CSC 410", "CSC 320"), ("CSC 410", "CSC 350")
        ];
        var courseIds = courses.Values.Select(c => c.Id).ToArray();
        var prerequisites = (await db.CoursePrerequisites.Where(p => courseIds.Contains(p.CourseId))
            .Select(p => new { p.CourseId, p.PrerequisiteCourseId }).ToListAsync())
            .Select(p => (p.CourseId, p.PrerequisiteCourseId)).ToHashSet();
        foreach (var (number, prerequisite) in requiredCourses)
        {
            var courseId = courses[number].Id;
            var prerequisiteId = courses[prerequisite].Id;
            if (prerequisites.Add((courseId, prerequisiteId)))
                db.CoursePrerequisites.Add(new CoursePrerequisite { CourseId = courseId, PrerequisiteCourseId = prerequisiteId });
        }

        var histories = new (string UserName, string[] Courses)[]
        {
            ("student2", ["CSC 150", "CSC 250"]),
            ("student3", ["CSC 150", "CSC 250", "CSC 320", "CSC 350"]),
            ("student4", ["CSC 150", "CSC 250", "CSC 320"])
        };
        var completionDates = new Dictionary<string, DateOnly>
        {
            ["CSC 150"] = new(2025, 12, 12),
            ["CSC 250"] = new(2026, 5, 8),
            ["CSC 320"] = new(2026, 12, 4),
            ["CSC 350"] = new(2026, 12, 4)
        };
        var studentIds = students.Values.Select(s => s.Id).ToArray();
        var completions = (await db.CourseCompletions.Where(c => studentIds.Contains(c.StudentId))
            .Select(c => new { c.StudentId, c.CourseId }).ToListAsync())
            .Select(c => (c.StudentId, c.CourseId)).ToHashSet();
        foreach (var (userName, numbers) in histories)
        {
            var studentId = students[studentUserIds[userName]].Id;
            foreach (var number in numbers)
            {
                var courseId = courses[number].Id;
                if (completions.Add((studentId, courseId)))
                    db.CourseCompletions.Add(new CourseCompletion
                    {
                        StudentId = studentId, CourseId = courseId, CompletedOn = completionDates[number]
                    });
            }
        }

        await db.SaveChangesAsync();
    }
}
