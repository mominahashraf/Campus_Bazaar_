using System.Security.Claims;
using Campus_Bazaar_v1.Data;
using Campus_Bazaar_v1.Models;
using Campus_Bazaar_v1.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Campus_Bazaar_v1.Controllers;
[ApiController,Route("api/chat")]
public class CommunityChatController(ApplicationDbContext db):ControllerBase {
    private int? Caller=>int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var id)?id:null;
    public record MessageInput(string? MessageText);
    [HttpGet] public async Task<IActionResult> Get() {
        if(!Caller.HasValue)return Unauthorized();
        var now=DateTime.UtcNow;
        await db.ChatMessages.Where(m=>m.ExpiresAt<=now).ExecuteDeleteAsync();
        var list=await db.ChatMessages.Where(m=>m.ExpiresAt>now).OrderBy(m=>m.SentAt).ToListAsync();
        return Ok(ApiResponse<object>.SuccessResult(list,"Community messages retrieved."));
    }
    [HttpPost] public async Task<IActionResult> Post(MessageInput input) {
        if(!Caller.HasValue)return Unauthorized();
        var text=input.MessageText?.Trim();
        if(string.IsNullOrWhiteSpace(text)||text.Length>1000)return BadRequest(ApiResponse<object>.FailureResult("Enter a message of 1 to 1000 characters."));
        var user=await db.Users.Include(u=>u.Department).FirstOrDefaultAsync(u=>u.UserId==Caller&&u.AccountStatus=="Active");
        if(user==null)return Unauthorized();
        var message=new CommunityMessage{SenderRegNo=user.RegistrationNumber,SenderName=user.FullName,Department=user.Department?.DepartmentCode??"DS",MessageText=text};
        db.ChatMessages.Add(message);await db.SaveChangesAsync();
        return Ok(ApiResponse<object>.SuccessResult(message,"Message sent."));
    }
}
