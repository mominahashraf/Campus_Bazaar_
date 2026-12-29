using System.Text.Json;
using Campus_Bazaar_v1.Models;
using Microsoft.EntityFrameworkCore;
namespace Campus_Bazaar_v1.Data;
public static class InvitationStore
{
    public static async Task InitializeAsync(ApplicationDbContext db, IWebHostEnvironment environment)
    {
        // EnsureCreated does not migrate older SQLite databases; add the new table in place.
        if (db.Database.IsSqlite())
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS StudentInvitations (
                    RegistrationNumber TEXT NOT NULL PRIMARY KEY,
                    FullName TEXT NOT NULL,
                    CodeHash TEXT NOT NULL,
                    UserId INTEGER NULL,
                    ActivatedAt TEXT NULL,
                    LastLoginAt TEXT NULL,
                    LoginCount INTEGER NOT NULL DEFAULT 0
                );
                """);
        else
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.StudentInvitations',N'U') IS NULL
                CREATE TABLE dbo.StudentInvitations (
                    RegistrationNumber NVARCHAR(50) NOT NULL PRIMARY KEY,
                    FullName NVARCHAR(100) NOT NULL,
                    CodeHash NVARCHAR(255) NOT NULL,
                    UserId INT NULL,
                    ActivatedAt DATETIME2 NULL,
                    LastLoginAt DATETIME2 NULL,
                    LoginCount INT NOT NULL DEFAULT 0
                );
                """);
        var path = Path.Combine(environment.ContentRootPath, "Data", "Seed", "StudentInvitations.json");
        if (!File.Exists(path))
            throw new FileNotFoundException("The hashed student invitation roster is missing.", path);
        var seed = JsonSerializer.Deserialize<List<StudentInvitation>>(await File.ReadAllTextAsync(path)) ?? [];
        var current=(await db.StudentInvitations.Select(i=>i.RegistrationNumber).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach(var invitation in seed)
            if(current.Add(invitation.RegistrationNumber)) db.StudentInvitations.Add(invitation);
        await db.SaveChangesAsync();
        // Existing registered class students keep their current passwords. Mark those
        // invitation rows as already activated rather than permitting an OTP takeover.
        var pending=await db.StudentInvitations.Where(x=>x.ActivatedAt==null).ToListAsync();
        if(pending.Count>0)
        {
            var users=await db.Users.Where(u=>u.Role=="Student").ToListAsync();
            foreach(var i in pending)
            {
                var existing=users.FirstOrDefault(u=>Campus_Bazaar_v1.Services.RegistrationNumbers.Normalize(u.RegistrationNumber)==i.RegistrationNumber);
                if(existing!=null)
                { i.UserId=existing.UserId;i.ActivatedAt=existing.CreatedAt;i.CodeHash=""; }
            }
            await db.SaveChangesAsync();
        }
        Console.WriteLine($"Campus Bazaar invitation roster: {seed.Count} students loaded (existing activations kept).");
    }
}
