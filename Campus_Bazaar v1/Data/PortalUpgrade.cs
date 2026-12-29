using Campus_Bazaar_v1.Models;
using Microsoft.EntityFrameworkCore;
using System.Data;
namespace Campus_Bazaar_v1.Data;

public static class PortalUpgrade
{
    public static readonly (string Code, string Name, string Department, bool Sample)[] Catalog =
    [
        ("CSC-204","Software Engineering","DS",false),
        ("CSC-200","Data Structures and Algorithms","DS",false),
        ("DS-270","Introduction to Data Science","DS",false),
        ("CSC-203L","Computer Networks Lab","DS",false),
        ("CSC-203","Computer Networks","DS",false),
        ("CSC-200L","Data Structures and Algorithms Lab","DS",false),
        ("MA-234","Linear Algebra","DS",false),
        ("DS-270L","Introduction to Data Science Lab","DS",false),
        ("CSC-101","Programming Fundamentals","SE",true),
        ("CSC-102","Object-Oriented Programming","SE",true),
        ("CSC-302","Database Systems","SE",true),
        ("DS-310","Machine Learning","DS",true),
        ("MA-220","Probability and Statistics","DS",true),
        ("BDA-101","Introduction to Business Data Analytics","BDA",true),
        ("APC-101","Introduction to Applied Computing","APC",true),
        ("SE-301","Software Engineering Principles","SE",true)
    ];
    public static async Task InitializeAsync(ApplicationDbContext db)
    {
        if(db.Database.IsSqlite())
        {
            await AddSqliteColumn(db,"Users","Gender","TEXT NOT NULL DEFAULT ''");
            await AddSqliteColumn(db,"Resources","TargetDepartmentCode","TEXT NULL");
            await AddSqliteColumn(db,"Users","AssignedLoginHash","TEXT NULL");
        }
        else
        {
            await db.Database.ExecuteSqlRawAsync("""
                IF COL_LENGTH('dbo.Users','Gender') IS NULL ALTER TABLE dbo.Users ADD Gender NVARCHAR(10) NOT NULL DEFAULT '';
                IF COL_LENGTH('dbo.Users','AssignedLoginHash') IS NULL ALTER TABLE dbo.Users ADD AssignedLoginHash NVARCHAR(255) NULL;
                IF COL_LENGTH('dbo.Resources','TargetDepartmentCode') IS NULL ALTER TABLE dbo.Resources ADD TargetDepartmentCode NVARCHAR(10) NULL;
                IF OBJECT_ID(N'dbo.CK_ResourceActivities_ActivityType',N'C') IS NOT NULL
                  ALTER TABLE dbo.ResourceActivities DROP CONSTRAINT CK_ResourceActivities_ActivityType;
                ALTER TABLE dbo.ResourceActivities ADD CONSTRAINT CK_ResourceActivities_ActivityType CHECK (ActivityType IN ('View','Download','Upload'));
                """);
        }
        var depts=await db.Departments.ToDictionaryAsync(d=>d.DepartmentCode,d=>d.DepartmentId);
        foreach(var entry in Catalog)
        {
            var current=await db.Courses.FirstOrDefaultAsync(c=>c.CourseCode==entry.Code);
            if(current==null && depts.TryGetValue(entry.Department,out var dep))
                db.Courses.Add(new Course{CourseCode=entry.Code,CourseName=entry.Name,DepartmentId=dep});
            else if(current!=null && !entry.Sample) current.CourseName=entry.Name;
        }
        await db.SaveChangesAsync();
        // Migrate old sample course associations without deleting existing resources or courses.
        foreach(var (oldCode,newCode) in new[]{("CN-203","CSC-203L"),("MATH-201","MA-234")})
        {
            var old=await db.Courses.FirstOrDefaultAsync(c=>c.CourseCode==oldCode);
            var correct=await db.Courses.FirstOrDefaultAsync(c=>c.CourseCode==newCode);
            if(old!=null && correct!=null)
                await db.Resources.Where(r=>r.CourseId==old.CourseId).ExecuteUpdateAsync(s=>s.SetProperty(r=>r.CourseId,correct.CourseId));
        }
        // Older legitimate uploads predate the Upload event. Backfill once; never count seeded demos as actions.
        var historical=await db.Resources.AsNoTracking().Where(r=>!r.StorageKey.Contains("/seed-") &&
             !db.ResourceActivities.Any(a=>a.ResourceId==r.ResourceId && a.ActivityType=="Upload")).ToListAsync();
        foreach(var r in historical) db.ResourceActivities.Add(new ResourceActivity{ResourceId=r.ResourceId,UserId=r.UploadedByUserId,ActivityType="Upload",OccurredAt=r.CreatedAt});
        await db.SaveChangesAsync();
    }
    private static async Task AddSqliteColumn(ApplicationDbContext db,string table,string column,string type)
    {
        var conn=db.Database.GetDbConnection();
        var wasClosed=conn.State==ConnectionState.Closed;
        if(wasClosed) await conn.OpenAsync();
        bool found=false;
        try
        {
            await using(var cmd=conn.CreateCommand())
            {
                cmd.CommandText=$"PRAGMA table_info([{table}])";
                await using var reader=await cmd.ExecuteReaderAsync();
                while(await reader.ReadAsync()) if(reader.GetString(1)==column) found=true;
            }
            if(!found)
            {
                await using var cmd=conn.CreateCommand();
                cmd.CommandText=$"ALTER TABLE [{table}] ADD COLUMN [{column}] {type}";
                await cmd.ExecuteNonQueryAsync();
            }
        }
        finally { if(wasClosed) await conn.CloseAsync(); }
    }
}
