using System.Security.Claims;
using Campus_Bazaar_v1.Data;
using Campus_Bazaar_v1.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Campus_Bazaar_v1.Controllers;
[ApiController,Route("api/dashboard")]
public class DashboardController(ApplicationDbContext db):ControllerBase {
    private int? Caller=>int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var id)?id:null;
    [HttpGet("summary"),HttpGet("/api/students/dashboard")]
    public async Task<IActionResult> Get(string? department=null) {
        var id=Caller;if(!id.HasValue)return Unauthorized();
        var user=await db.Users.Include(u=>u.Department).FirstOrDefaultAsync(u=>u.UserId==id);
        if(user==null)return Unauthorized();
        var code=department??user.Department?.DepartmentCode;
        var uploads=await db.Resources.Include(r=>r.Course).ThenInclude(c=>c!.Department).Where(r=>r.UploadedByUserId==id).ToListAsync();
        var activity=await db.ResourceActivities.Where(a=>a.UserId==id).ToListAsync();
        return Ok(new DashboardSummaryDto {
            UserId=id,DepartmentCode=code,UploadsCount=uploads.Count,PublishedUploadsCount=uploads.Count(r=>r.Status=="Published"),FlaggedUploadsCount=uploads.Count(r=>r.Status=="Flagged"),DownloadsCount=activity.Count(a=>a.ActivityType=="Download"),ViewsCount=activity.Count(a=>a.ActivityType=="View"),ActiveMentorsCount=await db.Teachers.CountAsync(m=>m.IsActive),DepartmentResourcesCount=await db.Resources.CountAsync(r=>r.Status=="Published"&&(code==null||(r.TargetDepartmentCode??r.Course!.Department!.DepartmentCode)==code)),RecentResources=uploads.OrderByDescending(r=>r.CreatedAt).Take(10).Select(r=>new RecentResourceSummaryDto{ResourceId=r.ResourceId,Title=r.Title,FileType=r.FileType,FileSize=r.FileSize,Status=r.Status,CourseCode=r.Course?.CourseCode??"",DepartmentCode=r.TargetDepartmentCode??r.Course?.Department?.DepartmentCode??"",CreatedAt=r.CreatedAt}).ToList()
        });
    }
    [HttpGet("/api/profile/analytics")]
    public async Task<IActionResult> Analytics() {
        if(!Caller.HasValue)return Unauthorized();
        var uploads=await db.Resources.Where(r=>r.UploadedByUserId==Caller).Include(r=>r.Course).OrderByDescending(r=>r.CreatedAt).ToListAsync();
        var downloadRows=await (from a in db.ResourceActivities join r in db.Resources on a.ResourceId equals r.ResourceId where a.UserId==Caller&&a.ActivityType=="Download" orderby a.OccurredAt descending select new { id=r.ResourceId,title=r.Title,fileType=r.FileType,courseCode=r.Course!.CourseCode,date=a.OccurredAt }).ToListAsync();
        return Ok(new { uploads=uploads.Select(r=>new { id=r.ResourceId,title=r.Title,courseCode=r.Course?.CourseCode,fileType=r.FileType,status=r.Status,date=r.CreatedAt }),downloads=downloadRows,quizLabels=Array.Empty<string>(),quizScores=Array.Empty<int>(),categoryMix=uploads.GroupBy(r=>r.FileType).Select(g=>new{label=g.Key,count=g.Count()}) });
    }
}
