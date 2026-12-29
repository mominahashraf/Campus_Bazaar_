using Campus_Bazaar_v1.Models;
using Microsoft.EntityFrameworkCore;
namespace Campus_Bazaar_v1.Data;

public static class TeacherDirectoryUpgrade
{
    public static async Task InitializeAsync(ApplicationDbContext db)
    {
        // An additive migration only; keep all existing student, invitation and resource tables.
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (db.Database.IsSqlite())
        {
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS Teachers (
                    TeacherId INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                    FullName TEXT NOT NULL, DepartmentId INTEGER NOT NULL,
                    Gender TEXT NOT NULL DEFAULT '', Designation TEXT NOT NULL DEFAULT 'Faculty',
                    TeachingAreas TEXT NOT NULL DEFAULT '', IsActive INTEGER NOT NULL DEFAULT 1,
                    CreatedAt TEXT NOT NULL, UpdatedAt TEXT NULL,
                    FOREIGN KEY (DepartmentId) REFERENCES Departments(DepartmentId) ON DELETE RESTRICT
                );
                CREATE INDEX IF NOT EXISTS IX_Teachers_DepartmentId ON Teachers(DepartmentId);
                CREATE TABLE IF NOT EXISTS TeacherDirectorySeed (Id INTEGER NOT NULL PRIMARY KEY);
                """);
        }
        else
        {
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Teachers', N'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.Teachers (
                        TeacherId INT IDENTITY(1,1) PRIMARY KEY,
                        FullName NVARCHAR(100) NOT NULL, DepartmentId INT NOT NULL,
                        Gender NVARCHAR(12) NOT NULL DEFAULT '', Designation NVARCHAR(100) NOT NULL DEFAULT 'Faculty',
                        TeachingAreas NVARCHAR(600) NOT NULL DEFAULT '', IsActive BIT NOT NULL DEFAULT 1,
                        CreatedAt DATETIME2 NOT NULL, UpdatedAt DATETIME2 NULL,
                        FOREIGN KEY (DepartmentId) REFERENCES dbo.Departments(DepartmentId)
                    );
                    CREATE INDEX IX_Teachers_DepartmentId ON dbo.Teachers(DepartmentId);
                END;
                IF OBJECT_ID(N'dbo.TeacherDirectorySeed', N'U') IS NULL
                    CREATE TABLE dbo.TeacherDirectorySeed (Id INT NOT NULL PRIMARY KEY);
                """);
        }
        var seeded = await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM TeacherDirectorySeed WHERE Id = 1").SingleAsync();
        if (seeded == 0)
        {
            var ds = await db.Departments.FirstAsync(d => d.DepartmentCode == "DS");
            var seed = new (string Name, string Gender, string Areas)[]
            {
                ("Hijab Zehra Zaidi","Female","CSC-204 — Software Engineering"),
                ("Fatima Shafiq","Female","CSC-200 — Data Structures and Algorithms"),
                ("Shazia Arshad","Female","DS-270 — Introduction to Data Science\nDS-270L — Introduction to Data Science Lab"),
                ("Muhammad Hais Kayani","Male","CSC-203L — Computer Networks Lab"),
                ("Muhammad Ali","Male","CSC-203 — Computer Networks"),
                ("Muhammad Nazir","Male","CSC-200L — Data Structures and Algorithms Lab"),
                ("Amara Shafique","Female","MA-234 — Linear Algebra")
            };
            foreach (var (name, gender, areas) in seed)
            {
                if (!await db.Teachers.AnyAsync(t => t.FullName == name && t.DepartmentId == ds.DepartmentId))
                    db.Teachers.Add(new Teacher { FullName=name, Gender=gender, DepartmentId=ds.DepartmentId, TeachingAreas=areas });
            }
            await db.SaveChangesAsync();
            await db.Database.ExecuteSqlRawAsync("INSERT INTO TeacherDirectorySeed (Id) VALUES (1)");
        }
        await transaction.CommitAsync();
    }
}
