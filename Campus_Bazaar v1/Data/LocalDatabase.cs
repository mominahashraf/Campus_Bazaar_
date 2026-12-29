using Campus_Bazaar_v1.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
namespace Campus_Bazaar_v1.Data;
public static class LocalDatabase
{
    public static async Task InitializeAsync(IServiceProvider services, IWebHostEnvironment environment)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        await db.Database.EnsureCreatedAsync();
        if (await db.Departments.AnyAsync()) return;
        var departments = new[] {
            new Department { DepartmentCode = "DS", DepartmentName = "Data Science" },
            new Department { DepartmentCode = "SE", DepartmentName = "Software Engineering" },
            new Department { DepartmentCode = "BDA", DepartmentName = "Business Data Analytics" },
            new Department { DepartmentCode = "APC", DepartmentName = "Applied Computing" }
        };
        db.Departments.AddRange(departments);
        await db.SaveChangesAsync();
        var courses = new[] {
            new Course { CourseCode = "CSC-200", CourseName = "Data Structures and Algorithms", DepartmentId = departments[0].DepartmentId },
            new Course { CourseCode = "SE-301", CourseName = "Software Engineering Principles", DepartmentId = departments[1].DepartmentId },
            new Course { CourseCode = "BDA-101", CourseName = "Introduction to Business Data Analytics", DepartmentId = departments[2].DepartmentId },
            new Course { CourseCode = "APC-101", CourseName = "Introduction to Applied Computing", DepartmentId = departments[3].DepartmentId }
        };
        db.Courses.AddRange(courses);
        var student = new User { FullName = "Local Demo Student", RegistrationNumber = "2025-DS-999", Email = "demo.student@example.test", DepartmentId = departments[0].DepartmentId, Role = "Student" };
        var admin = new User { FullName = "Local Demo Administrator", RegistrationNumber = "ADM-IDS-01", Email = "demo.admin@example.test", DepartmentId = departments[0].DepartmentId, Role = "Admin" };
        var hasher = new PasswordHasher<User>();
        student.PasswordHash = hasher.HashPassword(student, Environment.GetEnvironmentVariable("CAMPUS_DEMO_STUDENT_PASSWORD") ?? "Student@2026");
        admin.PasswordHash = hasher.HashPassword(admin, Environment.GetEnvironmentVariable("CAMPUS_DEMO_ADMIN_PASSWORD") ?? "Admin@2026");
        db.Users.AddRange(student, admin);
        await db.SaveChangesAsync();
        // Reuse genuine source files bundled with the student's project; do not invent downloadable documents.
        var root = Path.Combine(environment.ContentRootPath, "Storage", "Resources");
        Directory.CreateDirectory(Path.Combine(root, "uploads", "resources"));
        var originalUploads = Path.GetFullPath(Path.Combine(environment.ContentRootPath, "..", "ml-service", "data", "uploads"));
        var seeds = new[] {
            ("CN_Lab03_HTTP_FTP.docx.pdf", "Computer Networks Lab 03 - HTTP and FTP", "CSC-203L", "Computer Networks Lab", 0, "Manuals"),
            ("DSA Proposal.docx", "DSA Project Proposal", "CSC-200", "Data Structures and Algorithms", 0, "Projects"),
            ("Euclidean_Vector_Spaces.pdf", "Euclidean Vector Spaces", "MA-234", "Linear Algebra", 0, "Notes"),
            ("Searching Lecture 4.pptx", "Searching Algorithms - Lecture 4", "CSC-200", "Data Structures and Algorithms", 0, "Notes")
        };
        foreach (var (filename, title, code, courseName, dept, category) in seeds)
        {
            var source = Path.Combine(originalUploads, filename);
            if (!File.Exists(source)) continue;
            var course = await db.Courses.FirstOrDefaultAsync(x => x.CourseCode == code);
            if (course == null) { course = new Course { CourseCode = code, CourseName = courseName, DepartmentId = departments[dept].DepartmentId }; db.Courses.Add(course); await db.SaveChangesAsync(); }
            var key = "uploads/resources/seed-" + filename.Replace(" ", "_");
            var target = Path.Combine(root, key);
            File.Copy(source, target, true);
            var bytes = await File.ReadAllBytesAsync(target);
            db.Resources.Add(new Resource { Title = title, Description = $"Category: {category} | Department: {departments[dept].DepartmentCode}", StorageKey = key, FileType = Path.GetExtension(filename).TrimStart('.').ToUpperInvariant(), FileSize = bytes.LongLength, FileHash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), CourseId = course.CourseId, UploadedByUserId = student.UserId, Status = "Published" });
        }
        db.Announcements.Add(new Announcement { Title = "Campus Bazaar local evaluation", Body = "This announcement is sample data for the localhost recovery database." });
        db.Mentors.Add(new Mentor { DepartmentId = departments[0].DepartmentId, FullName = "Demo Faculty Mentor", Email = "demo.mentor@example.test", Designation = "Sample faculty profile", Specialization = "Data Science & Programming", OfficeHours = "Mon / Wed, 2–4 PM" });
        await db.SaveChangesAsync();
    }
}
