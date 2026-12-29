using Campus_Bazaar_v1.Data;
using Campus_Bazaar_v1.DTOs;
using Campus_Bazaar_v1.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Campus_Bazaar_v1.Controllers;
[ApiController,Route("api/announcements")]
public class AnnouncementsController(ApplicationDbContext db):ControllerBase {
    [HttpGet] public async Task<IActionResult> Get([FromQuery]string? department,[FromQuery]int? departmentId) {
        var items=await AdminController.Notices(db);
        var code=DepartmentCodeHelper.NormalizeCode(department);
        if(departmentId.HasValue) code=await db.Departments.Where(x=>x.DepartmentId==departmentId).Select(x=>x.DepartmentCode).FirstOrDefaultAsync()??code;
        if(code!=""&&code!="ALL") items=items.Where(x=>x.Department==code||x.Department=="ALL").ToList();
        return Ok(new AnnouncementsResponseDto{Announcements=items});
    }
}
