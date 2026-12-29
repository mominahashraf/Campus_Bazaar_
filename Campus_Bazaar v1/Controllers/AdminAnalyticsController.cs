using System.Security.Claims;
using Campus_Bazaar_v1.Data;
using Campus_Bazaar_v1.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Campus_Bazaar_v1.Controllers;

[ApiController, Route("api/admin/analytics")]
public class AdminAnalyticsController(ApplicationDbContext db):ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery]string period="daily",[FromQuery]int offsetMinutes=0,CancellationToken ct=default)
    {
        if(!User.IsInRole("Admin") || !int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var adminId) ||
            !await db.Users.AnyAsync(u=>u.UserId==adminId && u.Role=="Admin" && u.AccountStatus=="Active",ct))
            return StatusCode(403,ApiResponse<object>.FailureResult("Admin login required."));
        if(period!="hourly" && period!="daily" && period!="weekly") return BadRequest(ApiResponse<object>.FailureResult("Select hourly, daily or weekly."));
        offsetMinutes=Math.Clamp(offsetMinutes,-840,840);
        var now=DateTime.UtcNow;
        var localNow=now.AddMinutes(offsetMinutes);
        int span=period=="hourly"?24:period=="weekly"?8:7;
        var interval=period=="hourly"?TimeSpan.FromHours(1):period=="weekly"?TimeSpan.FromDays(7):TimeSpan.FromDays(1);
        var last=period=="hourly"?localNow.Date.AddHours(localNow.Hour):period=="weekly"?localNow.Date.AddDays(-((7+(int)localNow.DayOfWeek-1)%7)):localNow.Date;
        var first=last-(span-1)*interval;
        var utcStart=first.AddMinutes(-offsetMinutes);
        var utcEnd=(last+interval).AddMinutes(-offsetMinutes);
        var events=await (from a in db.ResourceActivities.AsNoTracking()
            join r in db.Resources on a.ResourceId equals r.ResourceId
            join c in db.Courses on r.CourseId equals c.CourseId
            join d in db.Departments on c.DepartmentId equals d.DepartmentId
            join u in db.Users on a.UserId equals (int?)u.UserId
            where u.Role=="Student" && a.OccurredAt>=utcStart && a.OccurredAt<utcEnd
                && (a.ActivityType=="Upload" || a.ActivityType=="View" || a.ActivityType=="Download")
            orderby a.OccurredAt descending
            select new {a.ActivityId,a.ResourceId,a.UserId,a.ActivityType,a.OccurredAt,r.Title,c.CourseCode,department=r.TargetDepartmentCode??d.DepartmentCode,student=u.RegistrationNumber}).ToListAsync(ct);
        var invitations=await db.StudentInvitations.AsNoTracking().ToListAsync(ct);
        var series=Enumerable.Range(0,span).Select(i=>{
            var start=first+i*interval;
            var startUtc=start.AddMinutes(-offsetMinutes);
            var endUtc=startUtc+interval;
            var e=events.Where(a=>a.OccurredAt>=startUtc && a.OccurredAt<endUtc).ToList();
            return new {label=period=="hourly"?start.ToString("HH:mm"):period=="weekly"?start.ToString("MMM d"):start.ToString("ddd, MMM d"),
                startUtc,uploads=e.Count(a=>a.ActivityType=="Upload"),views=e.Count(a=>a.ActivityType=="View"),downloads=e.Count(a=>a.ActivityType=="Download"),
                registrations=invitations.Count(a=>a.ActivatedAt>=startUtc && a.ActivatedAt<endUtc)};
        }).ToList();
        var topCourses=events.GroupBy(a=>a.CourseCode).Select(g=>new {courseCode=g.Key,uploads=g.Count(a=>a.ActivityType=="Upload"),views=g.Count(a=>a.ActivityType=="View"),downloads=g.Count(a=>a.ActivityType=="Download"),total=g.Count()}).OrderByDescending(g=>g.total).Take(8).ToList();
        var deptCodes=await db.Departments.Select(d=>d.DepartmentCode).ToListAsync(ct);
        var departments=deptCodes.Select(code=>new {department=code,total=events.Count(a=>a.department==code)}).ToList();
        return Ok(ApiResponse<object>.SuccessResult(new {
            generatedAtUtc=now,period,
            totals=new {uploads=events.Count(a=>a.ActivityType=="Upload"),views=events.Count(a=>a.ActivityType=="View"),downloads=events.Count(a=>a.ActivityType=="Download"),activeStudents=events.Select(a=>a.UserId).Distinct().Count()},
            summary=new {documents=await db.Resources.CountAsync(r=>r.Status=="Published",ct),students=await db.Users.CountAsync(u=>u.Role=="Student",ct),pendingReports=await db.ResourceReports.CountAsync(r=>r.Status=="Pending"||r.Status=="UnderReview",ct),notices=await db.Announcements.CountAsync(ct),invited=invitations.Count,registeredInvites=invitations.Count(i=>i.ActivatedAt!=null)},
            series,topCourses,departments,
            recent=events.Take(15).Select(a=>new {a.ActivityType,a.OccurredAt,a.Title,a.CourseCode,a.student})
        },"Live database analytics."));
    }
}
