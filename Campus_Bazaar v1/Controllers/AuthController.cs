using System.Security.Claims;
using Campus_Bazaar_v1.Data;
using Campus_Bazaar_v1.DTOs;
using Campus_Bazaar_v1.Models;
using Campus_Bazaar_v1.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Campus_Bazaar_v1.Controllers
{
    [ApiController]
    [Route("api/auth")]
    public class AuthController : ControllerBase
    {
        private static readonly HashSet<string> AllowedRoles = new(StringComparer.OrdinalIgnoreCase)
        {
            "Student",
            "Mentor",
            "Admin"
        };

        private readonly ApplicationDbContext _context;
        private readonly JwtTokenService _jwtTokenService;
        private readonly PasswordHasher<User> _passwordHasher;

        public AuthController(ApplicationDbContext context, JwtTokenService jwtTokenService)
        {
            _context = context;
            _jwtTokenService = jwtTokenService;
            _passwordHasher = new PasswordHasher<User>();
        }

        [HttpPost("register")]
        [HttpPost("activate")]
        public async Task<IActionResult> Register(
            [FromBody] RegisterRequestDto request, CancellationToken cancellationToken = default)
        {
            var reg = RegistrationNumbers.Normalize(request.RegistrationNumber);
            var invitation=await _context.StudentInvitations.AsNoTracking().FirstOrDefaultAsync(i=>i.RegistrationNumber==reg,cancellationToken);
            if(invitation==null || invitation.ActivatedAt.HasValue ||
                !CheckHash(invitation.CodeHash,request.InvitationCode.Trim()))
                return Unauthorized(ApiResponse<AuthResponseDto>.FailureResult("Invalid or already-used invitation code. Check your roll number or sign in with your permanent password."));
            if(string.IsNullOrWhiteSpace(request.FullName) || string.IsNullOrWhiteSpace(request.Email))
                return BadRequest(ApiResponse<object>.FailureResult("Full name and university email are required."));
            if(!request.UseAssignedPassword && (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length<8 || request.Password==request.InvitationCode.Trim()))
                return BadRequest(ApiResponse<object>.FailureResult("Choose a new password of 8 or more characters, different from your assigned code."));
            var department=await _context.Departments.FirstOrDefaultAsync(d=>d.DepartmentCode=="DS",cancellationToken);
            if(department==null) return BadRequest(ApiResponse<AuthResponseDto>.FailureResult("Data Science department is missing."));
            var email=request.Email.Trim().ToLowerInvariant();

            await using var transaction=await _context.Database.BeginTransactionAsync(cancellationToken);
            if(await _context.Users.AnyAsync(u=>u.RegistrationNumber==reg || u.Email.ToLower()==email,cancellationToken))
                return Conflict(ApiResponse<AuthResponseDto>.FailureResult("Roll number or email already belongs to an account. Please sign in or contact your administrator."));
            var now=DateTime.UtcNow;
            // Atomically consume the invitation, so two simultaneous activation requests cannot reuse it.
            var claimed=await _context.StudentInvitations.Where(i=>i.RegistrationNumber==reg && i.ActivatedAt==null)
                .ExecuteUpdateAsync(s=>s.SetProperty(i=>i.ActivatedAt,now).SetProperty(i=>i.CodeHash,""),cancellationToken);
            if(claimed!=1) return Conflict(ApiResponse<AuthResponseDto>.FailureResult("Invitation is already activated."));
            var user=new User { FullName=request.FullName.Trim(), Gender=request.Gender.ToLowerInvariant(), RegistrationNumber=reg, Email=email, Role="Student", DepartmentId=department.DepartmentId, Department=department, AccountStatus="Active", CreatedAt=now };
            user.PasswordHash=_passwordHasher.HashPassword(user,request.UseAssignedPassword?request.InvitationCode.Trim():request.Password!);
            // Custom-password mode additionally accepts the assigned credential once at first sign-in.
            user.AssignedLoginHash=request.UseAssignedPassword?null:invitation.CodeHash;
            _context.Users.Add(user);
            await _context.SaveChangesAsync(cancellationToken);
            await _context.StudentInvitations.Where(i=>i.RegistrationNumber==reg)
                .ExecuteUpdateAsync(s=>s.SetProperty(i=>i.UserId,user.UserId).SetProperty(i=>i.LastLoginAt,(DateTime?)null).SetProperty(i=>i.LoginCount,0),cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return StatusCode(201,ApiResponse<UserProfileDto>.SuccessResult(MapToProfileDto(user),"Registration successful. Please sign in using your assigned password or your selected personal password."));
        }

        [HttpPost("login")]
        public async Task<ActionResult<ApiResponse<AuthResponseDto>>> Login([FromBody] LoginRequestDto request, CancellationToken cancellationToken = default)
        {
            var reg=RegistrationNumbers.Normalize(request.RegistrationNumber);
            var email=request.Email?.Trim().ToLowerInvariant();
            var invite=string.IsNullOrWhiteSpace(reg)?null:await _context.StudentInvitations.AsNoTracking().FirstOrDefaultAsync(i=>i.RegistrationNumber==reg,cancellationToken);
            var invitedUserId=invite?.UserId;
            var user=await _context.Users.Include(u=>u.Department).FirstOrDefaultAsync(u=>
                (invitedUserId.HasValue && u.UserId==invitedUserId) ||
                (!string.IsNullOrEmpty(reg) && u.RegistrationNumber.ToUpper()==reg) ||
                (!string.IsNullOrEmpty(email) && u.Email.ToLower()==email),cancellationToken);
            if(user==null)
            {
                if(invite!=null && invite.ActivatedAt==null && CheckHash(invite.CodeHash,request.Password.Trim()))
                    return Conflict(new { success=false, registrationRequired=true, message="Register your account before signing in. Use the assigned code on the registration page." });
                return Unauthorized(ApiResponse<AuthResponseDto>.FailureResult("Invalid credentials. Register first, then use your roll number and registered password."));
            }
            if(!string.Equals(user.AccountStatus,"Active",StringComparison.OrdinalIgnoreCase))
                return StatusCode(403,ApiResponse<AuthResponseDto>.FailureResult("Your account is suspended. Contact the administrator."));
            if(user.Role!="Student" && user.Role!="Mentor")
                return Unauthorized(ApiResponse<AuthResponseDto>.FailureResult("Please use the admin portal."));
            PasswordVerificationResult result;
            try { result=_passwordHasher.VerifyHashedPassword(user,user.PasswordHash,request.Password); }
            catch(FormatException) { result=PasswordVerificationResult.Failed; }
            var initialAssigned=result==PasswordVerificationResult.Failed && user.AssignedLoginHash!=null && CheckHash(user.AssignedLoginHash,request.Password.Trim());
            if(result==PasswordVerificationResult.Failed && !initialAssigned)
                return Unauthorized(ApiResponse<AuthResponseDto>.FailureResult("Invalid credentials. Enter your registered password."));
            if(result==PasswordVerificationResult.SuccessRehashNeeded) user.PasswordHash=_passwordHasher.HashPassword(user,request.Password);
            if(user.AssignedLoginHash!=null)
            {
                // The fallback is consumed on the first successful login, even if a personal password was used.
                var cleared=await _context.Users.Where(u=>u.UserId==user.UserId && u.AssignedLoginHash!=null).ExecuteUpdateAsync(s=>s.SetProperty(u=>u.AssignedLoginHash,(string?)null),cancellationToken);
                if(initialAssigned && cleared!=1) return Unauthorized(ApiResponse<AuthResponseDto>.FailureResult("Assigned first-login code was already used. Use your personal password."));
                user.AssignedLoginHash=null;
            }
            await _context.SaveChangesAsync(cancellationToken);
            await _context.StudentInvitations.Where(i=>i.UserId==user.UserId).ExecuteUpdateAsync(s=>s
                .SetProperty(i=>i.LastLoginAt,DateTime.UtcNow).SetProperty(i=>i.LoginCount,i=>i.LoginCount+1),cancellationToken);
            return Ok(ApiResponse<AuthResponseDto>.SuccessResult(BuildResponse(user,request.RememberMe),"Login successful."));
        }

        private bool CheckHash(string hash,string code)
        {
            if(string.IsNullOrWhiteSpace(hash)||string.IsNullOrEmpty(code)) return false;
            try { return _passwordHasher.VerifyHashedPassword(new User(),hash,code)!=PasswordVerificationResult.Failed; }
            catch(FormatException) { return false; }
        }

        private AuthResponseDto BuildResponse(User user,bool rememberMe)
        {
            var (token,expires)=_jwtTokenService.GenerateToken(user,rememberMe);
            return new AuthResponseDto { Token=token,ExpiresAtUtc=expires,TokenType="Bearer",User=MapToProfileDto(user) };
        }

        [HttpGet("me")]
        [HttpGet("/api/users/me")]
        public async Task<ActionResult<ApiResponse<UserProfileDto>>> GetCurrentUser(
            CancellationToken cancellationToken = default)
        {
            var userId = GetAuthenticatedUserId();
            if (!userId.HasValue)
            {
                return Unauthorized(ApiResponse<UserProfileDto>.FailureResult(
                    "Valid authentication token is required."
                ));
            }

            var user = await _context.Users
                .AsNoTracking()
                .Include(u => u.Department)
                .FirstOrDefaultAsync(u => u.UserId == userId.Value, cancellationToken);

            if (user == null)
            {
                return NotFound(ApiResponse<UserProfileDto>.FailureResult(
                    "User profile not found."
                ));
            }

            if (!string.Equals(user.AccountStatus, "Active", StringComparison.OrdinalIgnoreCase))
            {
                return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<UserProfileDto>.FailureResult(
                    $"Account is currently {user.AccountStatus}."
                ));
            }

            return Ok(ApiResponse<UserProfileDto>.SuccessResult(
                MapToProfileDto(user),
                "User profile retrieved successfully."
            ));
        }

        [HttpPut("me")]
        [HttpPut("/api/users/me")]
        public async Task<ActionResult<ApiResponse<UserProfileDto>>> UpdateCurrentUser(
            [FromBody] UpdateProfileRequestDto request,
            CancellationToken cancellationToken = default)
        {
            var userId = GetAuthenticatedUserId();
            if (!userId.HasValue)
            {
                return Unauthorized(ApiResponse<UserProfileDto>.FailureResult(
                    "Valid authentication token is required."
                ));
            }

            var user = await _context.Users
                .Include(u => u.Department)
                .FirstOrDefaultAsync(u => u.UserId == userId.Value, cancellationToken);

            if (user == null)
            {
                return NotFound(ApiResponse<UserProfileDto>.FailureResult(
                    "User profile not found."
                ));
            }

            if (!string.Equals(user.AccountStatus, "Active", StringComparison.OrdinalIgnoreCase))
            {
                return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<UserProfileDto>.FailureResult(
                    $"Account is currently {user.AccountStatus}."
                ));
            }

            var department = await ResolveDepartmentAsync(request.DepartmentId, request.DepartmentCode, cancellationToken);
            if (department == null)
            {
                return BadRequest(ApiResponse<UserProfileDto>.FailureResult(
                    "A valid DepartmentId or DepartmentCode is required."
                ));
            }

            user.FullName = request.FullName.Trim();
            user.DepartmentId = department.DepartmentId;
            user.Department = department;

            await _context.SaveChangesAsync(cancellationToken);

            return Ok(ApiResponse<UserProfileDto>.SuccessResult(
                MapToProfileDto(user),
                "User profile updated successfully."
            ));
        }

        private async Task<Department?> ResolveDepartmentAsync(
            int? departmentId,
            string? departmentCode,
            CancellationToken cancellationToken)
        {
            if (departmentId.HasValue && departmentId.Value > 0)
            {
                return await _context.Departments
                    .AsNoTracking()
                    .FirstOrDefaultAsync(d => d.DepartmentId == departmentId.Value, cancellationToken);
            }

            if (!string.IsNullOrWhiteSpace(departmentCode))
            {
                var cleanCode = departmentCode.Trim();
                return await _context.Departments
                    .AsNoTracking()
                    .FirstOrDefaultAsync(d => d.DepartmentCode == cleanCode, cancellationToken);
            }

            return null;
        }

        private static string? NormalizeRole(string? requestedRole)
        {
            if (string.IsNullOrWhiteSpace(requestedRole))
            {
                return "Student";
            }

            var trimmed = requestedRole.Trim();
            if (!AllowedRoles.Contains(trimmed))
            {
                return null;
            }

            return char.ToUpperInvariant(trimmed[0]) + trimmed[1..].ToLowerInvariant();
        }

        private int? GetAuthenticatedUserId()
        {
            var candidates = new[]
            {
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                User.FindFirstValue("nameid"),
                User.FindFirstValue("sub")
            };

            foreach (var raw in candidates)
            {
                if (!string.IsNullOrWhiteSpace(raw) && int.TryParse(raw.Trim(), out var parsedId) && parsedId > 0)
                {
                    return parsedId;
                }
            }

            return null;
        }

        private static UserProfileDto MapToProfileDto(User user)
        {
            return new UserProfileDto
            {
                UserId = user.UserId,
                Gender = user.Gender,
                FullName = user.FullName,
                RegistrationNumber = user.RegistrationNumber,
                Email = user.Email,
                Role = user.Role,
                AccountStatus = user.AccountStatus,
                DepartmentId = user.DepartmentId,
                DepartmentCode = user.Department?.DepartmentCode ?? string.Empty,
                DepartmentName = user.Department?.DepartmentName ?? string.Empty,
                CreatedAt = user.CreatedAt
            };
        }
    }
}