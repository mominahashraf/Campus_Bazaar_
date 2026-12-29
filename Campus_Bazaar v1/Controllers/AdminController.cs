using System.Security.Claims;
using Campus_Bazaar_v1.Data;
using Campus_Bazaar_v1.DTOs;
using Campus_Bazaar_v1.Models;
using Campus_Bazaar_v1.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Campus_Bazaar_v1.Controllers;
[ApiController]
public class AdminController(ApplicationDbContext db, JwtTokenService jwt) : ControllerBase
{
    private int? Caller => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    private bool IsAdmin => User.IsInRole("Admin") && Caller.HasValue;
    private IActionResult Denied() => StatusCode(403, ApiResponse<object>.FailureResult("Admin login required."));
    private IActionResult Fail(string message, int status=400) => StatusCode(status, ApiResponse<object>.FailureResult(message));
    private IActionResult Success(object? value, string message="Success") => Ok(ApiResponse<object>.SuccessResult(value!, message));
    public record AdminLogin(string AdminId, string Password);
    public record StudentInput(string? FullName, string? RegistrationNumber, string? Email, string? DepartmentCode, string? Status, string? Password);
    public record StatusInput(string? AccountStatus, string? Status, bool? IsActive);
    public record NoticeInput(string? Title, string? Department, string? Body);
    private async Task Log(string action, string summary, int? user=null,int? resource=null,int? report=null) {
        if (Caller.HasValue) db.AdminAuditLogs.Add(new AdminAuditLog { AdminUserId=Caller.Value, ActionType=action, ActionSummary=summary, TargetUserId=user, TargetResourceId=resource, TargetReportId=report });
        await db.SaveChangesAsync();
    }

    [HttpPost("api/admin/login")]
    public async Task<IActionResult> Login(AdminLogin input) {
        var id=input.AdminId.Trim().ToUpperInvariant();
        var user=await db.Users.FirstOrDefaultAsync(x=>x.RegistrationNumber.ToUpper()==id && x.Role=="Admin" && x.AccountStatus=="Active");
        if(user==null) return Fail("Invalid administrator credentials.",401);
        try { if(new PasswordHasher<User>().VerifyHashedPassword(user,user.PasswordHash,input.Password)==PasswordVerificationResult.Failed) return Fail("Invalid administrator credentials.",401); }
        catch (FormatException) { return Fail("Administrator password is not initialized.",401); }
        var (token,expires)=jwt.GenerateToken(user);
        return Success(new { token, expiresAtUtc=expires, adminId=user.RegistrationNumber, name=user.FullName, fullName=user.FullName, role=user.Role });
    }

    [HttpGet("api/admin/students")]
    [HttpGet("api/admin/users")]
    public async Task<IActionResult> GetUsers() {
        if(!IsAdmin) return Denied();
        var users=await db.Users.Where(u=>u.Role=="Student").Include(u=>u.Department).OrderBy(u=>u.FullName)
            .Select(u=>new { id=u.UserId,userId=u.UserId,name=u.FullName,fullName=u.FullName,regNo=u.RegistrationNumber,registrationNumber=u.RegistrationNumber,u.Email,u.Gender, department=u.Department!.DepartmentCode,departmentCode=u.Department!.DepartmentCode,status=u.AccountStatus,accountStatus=u.AccountStatus,u.Role,uploads=u.UploadedResources.Count }).ToListAsync();
        return Success(users);
    }

    [HttpGet("api/admin/invitations")]
    public async Task<IActionResult> GetInvitations()
    {
        if(!IsAdmin) return Denied();
        var rows=await db.StudentInvitations.OrderBy(i=>i.RegistrationNumber).Select(i=>new {
            i.RegistrationNumber,i.FullName,i.ActivatedAt,i.LastLoginAt,i.LoginCount,
            status=i.ActivatedAt.HasValue?"Activated":"Pending"
        }).ToListAsync();
        return Success(rows);
    }

    [HttpPost("api/admin/students")]
    public async Task<IActionResult> CreateStudent(StudentInput input) {
        if(!IsAdmin) return Denied();
        if(string.IsNullOrWhiteSpace(input.Password)||input.Password.Length<6) return Fail("A password of at least 6 characters is required.");
        var user=new User { Role="Student" };
        var error=await ApplyStudent(user,input);
        if(error!=null) return error;
        if(await db.StudentInvitations.AnyAsync(i=>i.RegistrationNumber==user.RegistrationNumber && i.ActivatedAt==null))
            return Fail("This roll number is invited. Ask the student to activate with their invitation code.",409);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        await Log("CreateUser","Student account created.",user.UserId);
        return Success(new { id=user.UserId,userId=user.UserId,name=user.FullName,fullName=user.FullName,regNo=user.RegistrationNumber,registrationNumber=user.RegistrationNumber,user.Email,department=input.DepartmentCode,departmentCode=input.DepartmentCode,status=user.AccountStatus,uploads=0 });
    }
    [HttpPut("api/admin/students/{id:int}")]
    public async Task<IActionResult> UpdateStudent(int id,StudentInput input) {
        if(!IsAdmin) return Denied();
        var user=await db.Users.FirstOrDefaultAsync(x=>x.UserId==id && x.Role=="Student");
        if(user==null) return Fail("Student not found.",404);
        var error=await ApplyStudent(user,input);
        if(error!=null) return error;
        await Log("UpdateUser","Student account updated.",id);
        return Success(new { id });
    }
    private async Task<IActionResult?> ApplyStudent(User user,StudentInput input) {
        if(string.IsNullOrWhiteSpace(input.FullName)||string.IsNullOrWhiteSpace(input.RegistrationNumber)||string.IsNullOrWhiteSpace(input.Email)) return Fail("Name, registration number and email are required.");
        var reg=RegistrationNumbers.Normalize(input.RegistrationNumber);
        var email=input.Email.Trim().ToLowerInvariant();
        if(await db.Users.AnyAsync(x=>x.UserId!=user.UserId&&(x.RegistrationNumber.ToUpper()==reg||x.Email.ToLower()==email))) return Fail("Email or registration number already exists.",409);
        var code=DepartmentCodeHelper.NormalizeCode(input.DepartmentCode);
        var dept=await db.Departments.FirstOrDefaultAsync(x=>x.DepartmentCode==code);
        if(dept==null) return Fail("Select a valid department.");
        user.FullName=input.FullName.Trim();user.RegistrationNumber=reg;user.Email=email;user.DepartmentId=dept.DepartmentId;
        user.AccountStatus=string.Equals(input.Status,"Suspended",StringComparison.OrdinalIgnoreCase)?"Suspended":"Active";
        if(!string.IsNullOrWhiteSpace(input.Password)) {
            if(input.Password.Length<6) return Fail("Password must contain at least six characters.");
            user.PasswordHash=new PasswordHasher<User>().HashPassword(user,input.Password);user.AssignedLoginHash=null;
        }
        return null;
    }
    [HttpPatch("api/admin/students/{id:int}/status")]
    [HttpPatch("api/admin/users/{id:int}/status")]
    public async Task<IActionResult> Status(int id,StatusInput input) {
        if(!IsAdmin) return Denied();
        var user=await db.Users.FirstOrDefaultAsync(x=>x.UserId==id&&x.Role=="Student");
        if(user==null) return Fail("Student not found.",404);
        var status=input.AccountStatus ?? input.Status ?? (input.IsActive==false?"Suspended":"Active");
        if(status!="Active"&&status!="Suspended") return Fail("Invalid account status.");
        user.AccountStatus=status;
        await Log("UpdateStatus","Account status changed to "+status,id);
        return Success(new { id,status });
    }
    [HttpDelete("api/admin/students/{id:int}")]
    public async Task<IActionResult> DeleteStudent(int id) {
        if(!IsAdmin) return Denied();
        var user=await db.Users.FirstOrDefaultAsync(x=>x.UserId==id&&x.Role=="Student");
        if(user==null) return Fail("Student not found.",404);
        if(await db.Resources.AnyAsync(r=>r.UploadedByUserId==id)||await db.ResourceReports.AnyAsync(r=>r.ReporterId==id)||await db.ResourceActivities.AnyAsync(r=>r.UserId==id)||await db.ResourceRatings.AnyAsync(r=>r.UserId==id)) return Fail("This account has academic activity. Suspend it instead to preserve its records.",409);
        // Keep the audit trail but unlink previous audit references before a true delete.
        foreach(var log in await db.AdminAuditLogs.Where(x=>x.TargetUserId==id).ToListAsync()) log.TargetUserId=null;
        db.Users.Remove(user);
        await Log("DeleteUser","Removed student "+user.RegistrationNumber);
        return Success(new { id });
    }
    [HttpPost("api/resources/{id:int}/report")]
    public async Task<IActionResult> Report(int id,ReportResourceRequestDto input) {
        if(!Caller.HasValue) return Fail("Login required.",401);
        if(string.IsNullOrWhiteSpace(input.Reason)) return Fail("Reason is required.");
        if(!await db.Resources.AnyAsync(r=>r.ResourceId==id&&r.Status=="Published")) return Fail("Resource not found.",404);
        var report=new ResourceReport { ResourceId=id, ReporterId=Caller.Value,Reason=input.Reason.Trim(),Details=input.Details };
        db.ResourceReports.Add(report);await db.SaveChangesAsync();
        return Success(new { reportId=report.ReportId,status=report.Status },"Report saved.");
    }
    [HttpGet("api/admin/reports")]
    public async Task<IActionResult> Reports() {
        if(!IsAdmin) return Denied();
        var reports=await (from r in db.ResourceReports
            join f in db.Resources on r.ResourceId equals f.ResourceId
            join u in db.Users on r.ReporterId equals u.UserId
            join c in db.Courses on f.CourseId equals c.CourseId
            join d in db.Departments on c.DepartmentId equals d.DepartmentId
            join up in db.Users on f.UploadedByUserId equals up.UserId
            where r.Status=="Pending" || r.Status=="UnderReview"
            orderby r.CreatedAt descending
            select new { r.ReportId,r.ResourceId,f.Title,c.CourseCode,department=f.TargetDepartmentCode??d.DepartmentCode,f.FileType,sizeKb=(f.FileSize+1023)/1024,uploader=up.FullName,r.Reason,r.Details,reportedBy=u.FullName,r.Status,r.CreatedAt }).ToListAsync();
        return Success(reports);
    }
    [HttpPost("api/admin/reports/{id:int}/dismiss")]
    public Task<IActionResult> Dismiss(int id)=>Resolve(id,new ResolveReportDto{Resolution="Dismissed"});
    [HttpPatch("api/admin/reports/{id:int}/resolve")]
    public async Task<IActionResult> Resolve(int id,ResolveReportDto input) {
        if(!IsAdmin) return Denied();
        var report=await db.ResourceReports.FindAsync(id);
        if(report==null) return Fail("Report not found.",404);
        report.Status=string.Equals(input.Resolution,"Dismissed",StringComparison.OrdinalIgnoreCase)?"Dismissed":"Resolved";
        report.ResolvedAt=DateTime.UtcNow;report.ReviewedByAdminId=Caller;report.ResolutionNotes=input.AdminNotes;
        if(input.RemoveResource) { var resource=await db.Resources.FindAsync(report.ResourceId); if(resource!=null) resource.Status="Flagged"; }
        await Log("ResolveReport","Report "+report.Status,resource:report.ResourceId,report:id);
        return Success(new { id,report.Status });
    }
    [HttpDelete("api/admin/resources/{id:int}")]
    public async Task<IActionResult> RemoveResource(int id) {
        if(!IsAdmin) return Denied();
        var resource=await db.Resources.FindAsync(id);
        if(resource==null) return Fail("Resource not found.",404);
        resource.Status="Flagged"; // retain history while withdrawing the file from student access
        foreach(var report in await db.ResourceReports.Where(r=>r.ResourceId==id&&r.Status=="Pending").ToListAsync()) {
            report.Status="Resolved";report.ReviewedByAdminId=Caller;report.ResolvedAt=DateTime.UtcNow;
        }
        await Log("RemoveResource","Resource withdrawn from repository.",resource:id);
        return Success(new { id });
    }
    [HttpGet("api/admin/moderation-logs")]
    public async Task<IActionResult> ModerationLogs() {
        if(!IsAdmin) return Denied();
        return Success(await db.AdminAuditLogs.OrderByDescending(x=>x.CreatedAt).Take(100).ToListAsync());
    }
    [HttpGet("api/admin/announcements")]
    public async Task<IActionResult> GetNotices() {
        if(!IsAdmin) return Denied();
        return Success(await Notices(db));
    }
    internal static async Task<List<AnnouncementItemDto>> Notices(ApplicationDbContext db) =>
        (await (from n in db.Announcements join d in db.Departments on n.DepartmentId equals (int?)d.DepartmentId into dep
                from d in dep.DefaultIfEmpty() orderby n.CreatedAt descending
                select new { n.AnnouncementId,n.Title,n.Body,n.CreatedAt,Department=d==null?"ALL":d.DepartmentCode }).ToListAsync())
        .Select(x=>new AnnouncementItemDto{Id=x.AnnouncementId,Title=x.Title,Body=x.Body,Date=x.CreatedAt.ToString("MMM dd, yyyy"),Department=x.Department}).ToList();
    [HttpPost("api/admin/announcements")]
    public async Task<IActionResult> CreateNotice(NoticeInput input) {
        if(!IsAdmin) return Denied();
        if(string.IsNullOrWhiteSpace(input.Title)||string.IsNullOrWhiteSpace(input.Body)) return Fail("Title and body are required.");
        var code=DepartmentCodeHelper.NormalizeCode(input.Department);
        int? dep=null;
        if(code!=""&&code!="ALL") { dep=await db.Departments.Where(x=>x.DepartmentCode==code).Select(x=>(int?)x.DepartmentId).FirstOrDefaultAsync();if(dep==null) return Fail("Invalid department."); }
        var notice=new Announcement{Title=input.Title.Trim(),Body=input.Body.Trim(),DepartmentId=dep};
        db.Announcements.Add(notice);await db.SaveChangesAsync();
        return Success(new { id=notice.AnnouncementId,title=notice.Title,body=notice.Body,department=dep.HasValue?code:"ALL",date=notice.CreatedAt.ToString("MMM dd, yyyy") });
    }
    [HttpDelete("api/admin/announcements/{id:int}")]
    public async Task<IActionResult> DeleteNotice(int id) {
        if(!IsAdmin) return Denied();var notice=await db.Announcements.FindAsync(id);if(notice==null) return Fail("Notice not found.",404);
        db.Announcements.Remove(notice);await db.SaveChangesAsync();return Success(new { id });
    }
}
