using System.ComponentModel.DataAnnotations;

namespace Campus_Bazaar_v1.DTOs
{
    public class RegisterRequestDto
    {
        [Required, MaxLength(50)] public string RegistrationNumber { get; set; } = "";
        [Required, MaxLength(150)] public string InvitationCode { get; set; } = "";
        [Required, MaxLength(100)] public string FullName { get; set; } = "";
        [Required, RegularExpression("(?i)^(male|female)$")] public string Gender { get; set; } = "";
        [MinLength(8), MaxLength(100)] public string? Password { get; set; }
        public bool UseAssignedPassword { get; set; } = true;
        [Required, EmailAddress, MaxLength(100)] public string Email { get; set; } = "";
        public bool RememberMe { get; set; } = true;
    }

    public class LoginRequestDto
    {
        [MaxLength(150)]
        public string? Email { get; set; }

        [MaxLength(50)]
        public string? RegistrationNumber { get; set; }

        [Required]
        [MaxLength(150)]
        public string Password { get; set; } = string.Empty;
        public bool RememberMe { get; set; } = true;
    }

    public class UpdateProfileRequestDto
    {
        [Required]
        [MaxLength(100)]
        public string FullName { get; set; } = string.Empty;

        public int? DepartmentId { get; set; }

        [MaxLength(10)]
        public string? DepartmentCode { get; set; }
    }

    public class UserProfileDto
    {
        public int UserId { get; set; }
        public string Gender { get; set; } = "";
        public string FullName { get; set; } = string.Empty;
        public string RegistrationNumber { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string AccountStatus { get; set; } = string.Empty;
        public int DepartmentId { get; set; }
        public string DepartmentCode { get; set; } = string.Empty;
        public string DepartmentName { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class AuthResponseDto
    {
        public string Token { get; set; } = string.Empty;
        public string TokenType { get; set; } = "Bearer";
        public DateTime ExpiresAtUtc { get; set; }
        public UserProfileDto User { get; set; } = new();
    }
}