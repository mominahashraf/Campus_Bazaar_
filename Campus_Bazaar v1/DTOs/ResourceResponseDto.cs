namespace Campus_Bazaar_v1.DTOs
{
    public class ResourceResponseDto
    {
        public int ResourceId { get; set; }
        public int Id => ResourceId;
        public string CourseCode { get; set; } = "";
        public string DepartmentCode { get; set; } = "";
        public string? Description { get; set; }
        public string UploaderName { get; set; } = "";
        public long FileSize { get; set; }
        public long SizeKb => (FileSize + 1023) / 1024;
        public long DownloadCount { get; set; }
        public DateTime UploadedAt => UploadDate;
        public string Category => (Description ?? "").Split('|').Select(s => s.Trim()).FirstOrDefault(s => s.StartsWith("Category:", StringComparison.OrdinalIgnoreCase))?.Split(':', 2)[1].Trim() is string category && category != "Notes" ? category : "PDFs";
        public string Title { get; set; } = string.Empty;
        public string Course { get; set; } = string.Empty;
        public string FileType { get; set; } = string.Empty;
        public DateTime UploadDate { get; set; }
    }
}