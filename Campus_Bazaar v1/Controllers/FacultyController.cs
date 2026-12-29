using Campus_Bazaar_v1.Data;
using Campus_Bazaar_v1.DTOs;
using Campus_Bazaar_v1.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Campus_Bazaar_v1.Controllers;

[ApiController, Route("api/faculty")]
public class FacultyController(ApplicationDbContext db) : ControllerBase
{
    private async Task<List<FacultyProfileDto>> Profiles() =>
        await db.Teachers.AsNoTracking().Where(t => t.IsActive).OrderBy(t => t.FullName)
            .Select(t => new FacultyProfileDto {
                MentorId=t.TeacherId, Name=t.FullName, Designation=t.Designation,
                DepartmentId=t.DepartmentId, Department=t.Department.DepartmentCode,
                DeptFull=t.Department.DepartmentName, Specialization=t.TeachingAreas,
                Avatar=t.Gender=="Female"?"assets/female m.jpg":t.Gender=="Male"?"assets/male m.jpg":"",
                IsActive=t.IsActive
            }).ToListAsync();

    [HttpGet] public async Task<IActionResult> Get(string? department,int? departmentId,string? availability,string? q)
    {
        var code=DepartmentCodeHelper.NormalizeCode(department);
        var list=(await Profiles()).Where(x=>(code==""||code=="ALL"||x.Department==code)
            &&(!departmentId.HasValue||x.DepartmentId==departmentId)
            &&(string.IsNullOrWhiteSpace(q)||$"{x.Name} {x.Specialization} {x.Department}".Contains(q,StringComparison.OrdinalIgnoreCase))).ToList();
        return Ok(new FacultyDirectoryResponseDto { Faculty=list, Mentors=list });
    }
    [HttpGet("{id:int}")] public async Task<IActionResult> Detail(int id)
    {
        var profile=(await Profiles()).FirstOrDefault(x=>x.MentorId==id);
        return profile==null?NotFound():Ok(ApiResponse<FacultyProfileDto>.SuccessResult(profile,"Faculty found."));
    }
}
