using System.ComponentModel.DataAnnotations;
namespace Campus_Bazaar_v1.Models;

// These mappings match the existing SQL Server scripts and also support the portable SQLite database.
public class ResourceActivity {
    [Key] public int ActivityId { get; set; }
    public int ResourceId { get; set; }
    public int? UserId { get; set; }
    public string ActivityType { get; set; } = "";
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
}
public class Mentor {
    [Key] public int MentorId { get; set; }
    public int? UserId { get; set; }
    public int DepartmentId { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string? Designation { get; set; }
    public string? Specialization { get; set; }
    public string? OfficeHours { get; set; }
    public string AvailabilityStatus { get; set; } = "Available";
    public string? Preferences { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
public class Announcement {
    [Key] public int AnnouncementId { get; set; }
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public int? DepartmentId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
public class ResourceReport {
    [Key] public int ReportId { get; set; }
    public int ResourceId { get; set; }
    public int ReporterId { get; set; }
    public string Reason { get; set; } = "";
    public string? Details { get; set; }
    public string Status { get; set; } = "Pending";
    public int? ReviewedByAdminId { get; set; }
    public string? ResolutionNotes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAt { get; set; }
}
public class CommunityMessage {
    [Key] public int MessageId { get; set; }
    public string SenderRegNo { get; set; } = "";
    public string SenderName { get; set; } = "";
    public string Department { get; set; } = "";
    public string MessageText { get; set; } = "";
    public DateTime SentAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddHours(24);
}
public class AdminAuditLog {
    [Key] public int AuditId { get; set; }
    public int AdminUserId { get; set; }
    public int? TargetUserId { get; set; }
    public int? TargetResourceId { get; set; }
    public int? TargetReportId { get; set; }
    public string ActionType { get; set; } = "";
    public string ActionSummary { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
