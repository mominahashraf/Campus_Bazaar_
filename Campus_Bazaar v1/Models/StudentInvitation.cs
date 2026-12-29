using System.ComponentModel.DataAnnotations;
namespace Campus_Bazaar_v1.Models;
public class StudentInvitation
{
    [Key, MaxLength(50)] public string RegistrationNumber { get; set; } = "";
    [MaxLength(100)] public string FullName { get; set; } = "";
    [MaxLength(255)] public string CodeHash { get; set; } = "";
    public int? UserId { get; set; }
    public DateTime? ActivatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public int LoginCount { get; set; }
}
