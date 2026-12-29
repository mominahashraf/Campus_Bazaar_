using System.ComponentModel.DataAnnotations;
namespace Campus_Bazaar_v1.Models;

// Directory profiles only. No UserId, password, or login role.
public class Teacher
{
    [Key] public int TeacherId { get; set; }
    [Required, MaxLength(100)] public string FullName { get; set; } = "";
    public int DepartmentId { get; set; }
    public Department Department { get; set; } = null!;
    [MaxLength(12)] public string Gender { get; set; } = "";
    [MaxLength(100)] public string Designation { get; set; } = "Faculty";
    [MaxLength(600)] public string TeachingAreas { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
