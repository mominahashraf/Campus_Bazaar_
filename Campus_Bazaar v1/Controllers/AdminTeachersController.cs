using System.Security.Claims;
using Campus_Bazaar_v1.Data;
using Campus_Bazaar_v1.DTOs;
using Campus_Bazaar_v1.Models;
using Campus_Bazaar_v1.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Campus_Bazaar_v1.Controllers;

[ApiController, Route("api/admin/teachers")]
public class AdminTeachersController(ApplicationDbContext db) : ControllerBase
{
    public record TeacherInput(string? FullName, string? DepartmentCode, string? Gender, string? Designation, string? TeachingAreas, bool? IsActive);
    private int? Caller => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var id)?id:null;
    private async Task<bool> CanManageAsync() => User.IsInRole("Admin") && Caller.HasValue
        && await db.Users.AnyAsync(u=>u.UserId==Caller.Value && u.Role=="Admin" && u.AccountStatus=="Active");
    private IActionResult Denied()=>StatusCode(403,ApiResponse<object>.FailureResult("Admin login required."));
    private IActionResult Fail(string message,int status=400)=>StatusCode(status,ApiResponse<object>.FailureResult(message));
    private IActionResult Success(object data)=>Ok(ApiResponse<object>.SuccessResult(data,"Success."));
    private void Audit(string action,string summary)=>db.AdminAuditLogs.Add(new AdminAuditLog {
        AdminUserId=Caller!.Value, ActionType=action, ActionSummary=summary
    });

    [HttpGet] public async Task<IActionResult> List()
    {
        if(!await CanManageAsync()) return Denied();
        return Success(await db.Teachers.AsNoTracking().OrderBy(t=>t.FullName).Select(t=>new {
            t.TeacherId,t.FullName,t.DepartmentId,DepartmentCode=t.Department.DepartmentCode,DepartmentName=t.Department.DepartmentName,
            t.Gender,t.Designation,t.TeachingAreas,t.IsActive,t.CreatedAt,t.UpdatedAt
        }).ToListAsync());
    }
    private async Task<IActionResult?> Apply(Teacher t, TeacherInput input)
    {
        var name=input.FullName?.Trim()??"";
        var designation=input.Designation?.Trim()??"";
        var areas=input.TeachingAreas?.Trim()??"";
        var gender=input.Gender?.Trim()??"";
        if(name.Length==0||name.Length>100) return Fail("Enter a teacher name (1–100 characters).");
        if(designation.Length>100||areas.Length>600) return Fail("Designation or teaching areas are too long.");
        if(gender!="Male"&&gender!="Female"&&gender!="") return Fail("Select a valid avatar preference.");
        var code=DepartmentCodeHelper.NormalizeCode(input.DepartmentCode);
        var dept=await db.Departments.SingleOrDefaultAsync(d=>d.DepartmentCode==code);
        if(dept==null) return Fail("Select a valid department.");
        if(await db.Teachers.AnyAsync(x=>x.TeacherId!=t.TeacherId && x.DepartmentId==dept.DepartmentId && x.FullName.ToLower()==name.ToLower()))
            return Fail("This teacher already exists in the selected department.",409);
        t.FullName=name;t.DepartmentId=dept.DepartmentId;t.Gender=gender;
        t.Designation=designation.Length==0?"Faculty":designation;t.TeachingAreas=areas;
        t.IsActive=input.IsActive??true;
        return null;
    }
    [HttpPost] public async Task<IActionResult> Create(TeacherInput input)
    {
        if(!await CanManageAsync()) return Denied();
        var t=new Teacher();
        var err=await Apply(t,input);if(err!=null)return err;
        db.Teachers.Add(t);Audit("CreateTeacher","Added faculty profile: "+t.FullName);
        await db.SaveChangesAsync();return Success(new { t.TeacherId });
    }
    [HttpPut("{id:int}")] public async Task<IActionResult> Update(int id,TeacherInput input)
    {
        if(!await CanManageAsync()) return Denied();
        var t=await db.Teachers.FindAsync(id);if(t==null)return Fail("Teacher not found.",404);
        var err=await Apply(t,input);if(err!=null)return err;
        t.UpdatedAt=DateTime.UtcNow;Audit("UpdateTeacher","Updated faculty profile: "+t.FullName);
        await db.SaveChangesAsync();return Success(new { t.TeacherId });
    }
    [HttpDelete("{id:int}")] public async Task<IActionResult> Delete(int id)
    {
        if(!await CanManageAsync()) return Denied();
        var t=await db.Teachers.FindAsync(id);if(t==null)return Fail("Teacher not found.",404);
        db.Teachers.Remove(t);Audit("DeleteTeacher","Removed faculty profile: "+t.FullName);
        await db.SaveChangesAsync();return Success(new { TeacherId=id });
    }
}
