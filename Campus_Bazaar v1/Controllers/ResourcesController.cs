using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Campus_Bazaar_v1.Data;
using Campus_Bazaar_v1.DTOs;
using Campus_Bazaar_v1.Mappers;
using Campus_Bazaar_v1.Models;
using CampusBazaar.DSA.DataStructures;
using CampusBazaar.DSA.Models;
using CampusBazaar.DSA.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;

namespace Campus_Bazaar_v1.Controllers
{
    [ApiController]
    [Route("api/resources")]
    public class ResourcesController : ControllerBase
    {
        private const long MaxFileSizeBytes = 1048576; // 1 MB = 1024 * 1024 bytes
        private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf",
            ".docx",
            ".pptx"
        };

        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _environment;
        private readonly IConfiguration _configuration;
        private readonly ILogger<ResourcesController> _logger;

        public ResourcesController(
            ApplicationDbContext context,
            IWebHostEnvironment environment,
            IConfiguration configuration,
            ILogger<ResourcesController> logger)
        {
            _context = context;
            _environment = environment;
            _configuration = configuration;
            _logger = logger;
        }

        [HttpGet]
        public async Task<ActionResult<ApiResponse<List<ResourceResponseDto>>>> GetResources(
            [FromQuery] string? q = null,
            [FromQuery] string? keyword = null,
            [FromQuery] int? courseId = null,
            [FromQuery] string? departmentCode = null,
            [FromQuery] string? fileType = null,
            [FromQuery] string? sortBy = "newest",
            CancellationToken cancellationToken = default)
        {
            var searchTerm = !string.IsNullOrWhiteSpace(q) ? q.Trim() : keyword?.Trim();
            var items = await QueryPublishedResourcesAsync(
                searchTerm,
                courseId,
                departmentCode,
                fileType,
                sortBy,
                cancellationToken);

            // Live SQL Server DTOs translated into pure DSA models
            List<ResourceItem> dsaItems = items.ToResourceItems();

            // TODO: Pass `dsaItems` into your CampusBazaar.DSA discovery/sorting service if needed

            return Ok(ApiResponse<List<ResourceResponseDto>>.SuccessResult(
                items,
                "Resources retrieved successfully."
            ));
        }

        [HttpGet("search")]
        public async Task<ActionResult<ApiResponse<List<ResourceResponseDto>>>> SearchResources(
            [FromQuery] string? q = null,
            [FromQuery] string? keyword = null,
            [FromQuery] int? courseId = null,
            [FromQuery] string? departmentCode = null,
            [FromQuery] string? fileType = null,
            [FromQuery] string? sortBy = "newest",
            CancellationToken cancellationToken = default)
        {
            var searchTerm = !string.IsNullOrWhiteSpace(q) ? q.Trim() : keyword?.Trim();
            var items = await QueryPublishedResourcesAsync(
                searchTerm,
                courseId,
                departmentCode,
                fileType,
                sortBy,
                cancellationToken);

            // Live SQL Server DTOs translated into pure DSA models
            List<ResourceItem> dsaItems = items.ToResourceItems();

            var discoveryService = new ResourceDiscoveryService(new ResourceRepository(), new Trie());
            foreach (var dsaItem in dsaItems)
            {
                discoveryService.AddResource(dsaItem);
            }

            List<ResourceItem> processedDsaItems = !string.IsNullOrWhiteSpace(searchTerm)
                ? discoveryService.SearchByTitlePrefix(searchTerm)
                : dsaItems;

            if (string.Equals(sortBy?.Trim(), "downloads", StringComparison.OrdinalIgnoreCase))
            {
                processedDsaItems = discoveryService.FilterAndSortByDownloads(
                    processedDsaItems,
                    fileType: fileType);
            }

            var matchedIds = processedDsaItems.Select(x => x.Id).ToHashSet();
            var finalItems = !string.IsNullOrWhiteSpace(searchTerm) || string.Equals(sortBy, "downloads", StringComparison.OrdinalIgnoreCase)
                ? processedDsaItems.Select(d => items.First(x => x.ResourceId == d.Id)).Concat(items.Where(dto => !matchedIds.Contains(dto.ResourceId))).ToList()
                : items;

            return Ok(ApiResponse<List<ResourceResponseDto>>.SuccessResult(
                finalItems,
                "Filtered resources retrieved successfully."
            ));
        }

        [HttpGet("/api/courses")]
        public async Task<IActionResult> GetCourses(CancellationToken cancellationToken)
        {
            var rows=await _context.Courses.Include(c=>c.Department).AsNoTracking().ToListAsync(cancellationToken);
            var catalog=PortalUpgrade.Catalog.Select((c,index)=>new { c.Code,c.Sample,index }).ToDictionary(c=>c.Code);
            return Ok(ApiResponse<object>.SuccessResult(rows.Where(c=>catalog.ContainsKey(c.CourseCode)).OrderBy(c=>catalog[c.CourseCode].index).Select(c=>new { c.CourseId,c.CourseCode,c.CourseName,departmentCode=c.Department?.DepartmentCode,isSample=catalog[c.CourseCode].Sample }).ToList(),"Available courses."));
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<ApiResponse<ResourceDetailDto>>> GetResourceById(
            int id,
            CancellationToken cancellationToken = default)
        {
            var (viewerId, _) = GetCallerIdentity();
            if(!viewerId.HasValue || !await _context.Users.AnyAsync(u=>u.UserId==viewerId && u.Role=="Student" && u.AccountStatus=="Active",cancellationToken))
                return Unauthorized(ApiResponse<object>.FailureResult("Sign in as an active student to access this resource."));

            var resource = await _context.Resources
                .AsNoTracking()
                .Include(r => r.Course)
                    .ThenInclude(c => c!.Department)
                .Include(r => r.Uploader)
                .FirstOrDefaultAsync(r => r.ResourceId == id && r.Status == "Published", cancellationToken);

            if (resource == null)
            {
                return NotFound(ApiResponse<ResourceDetailDto>.FailureResult(
                    $"Resource with ID {id} was not found."
                ));
            }

            await TryRecordActivityAsync(id, "View", cancellationToken);
            var (views, downloads) = await TryGetActivityCountsAsync(id, cancellationToken);

            var detail = new ResourceDetailDto
            {
                ResourceId = resource.ResourceId,
                Title = resource.Title,
                Description = resource.Description,
                Course = resource.Course != null ? resource.Course.CourseName : "Unassigned",
                CourseCode = resource.Course != null ? resource.Course.CourseCode : string.Empty,
                DepartmentCode = resource.TargetDepartmentCode ?? resource.Course?.Department?.DepartmentCode ?? string.Empty,
                FileType = resource.FileType,
                FileSize = resource.FileSize,
                UploaderName = resource.Uploader != null ? resource.Uploader.FullName : "Unknown",
                UploaderGender = resource.Uploader?.Gender ?? "",
                UploadedByUserId = resource.UploadedByUserId,
                Status = resource.Status,
                UploadDate = resource.CreatedAt,
                ViewCount = views,
                DownloadCount = downloads
            };

            return Ok(ApiResponse<ResourceDetailDto>.SuccessResult(
                detail,
                "Resource details retrieved successfully."
            ));
        }

        [HttpGet("{id:int}/download")]
        public async Task<IActionResult> DownloadResource(
            int id,
            CancellationToken cancellationToken = default)
        {
            var (viewerId, _) = GetCallerIdentity();
            if(!viewerId.HasValue || !await _context.Users.AnyAsync(u=>u.UserId==viewerId && u.Role=="Student" && u.AccountStatus=="Active",cancellationToken))
                return Unauthorized(ApiResponse<object>.FailureResult("Sign in as an active student to access this resource."));

            var resource = await _context.Resources
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.ResourceId == id && r.Status == "Published", cancellationToken);

            if (resource == null)
            {
                return NotFound(ApiResponse<object>.FailureResult(
                    $"Resource with ID {id} was not found."
                ));
            }

            var fullPath = ResolvePhysicalFilePath(resource.StorageKey);
            if (string.IsNullOrWhiteSpace(fullPath) || !System.IO.File.Exists(fullPath))
            {
                return NotFound(ApiResponse<object>.FailureResult(
                    "The requested resource file could not be located on the server."
                ));
            }

            await TryRecordActivityAsync(id, "Download", cancellationToken);

            var downloadFileName = BuildSafeDownloadFileName(resource.Title, resource.FileType, fullPath);
            var contentType = ResolveContentType(downloadFileName, resource.FileType);

            return PhysicalFile(fullPath, contentType, downloadFileName, enableRangeProcessing: true);
        }

        [HttpGet("{id:int}/preview")]
        public async Task<IActionResult> PreviewResource(int id,CancellationToken cancellationToken)
        {
            var (viewerId, _) = GetCallerIdentity();
            if(!viewerId.HasValue || !await _context.Users.AnyAsync(u=>u.UserId==viewerId && u.Role=="Student" && u.AccountStatus=="Active",cancellationToken))
                return Unauthorized();
            var resource=await _context.Resources.AsNoTracking().FirstOrDefaultAsync(r=>r.ResourceId==id && r.Status=="Published",cancellationToken);
            if(resource==null) return NotFound();
            if(resource.FileType.ToUpperInvariant()!="PDF") return BadRequest("Browser preview is available for PDF files only.");
            var path=ResolvePhysicalFilePath(resource.StorageKey);
            if(string.IsNullOrWhiteSpace(path)||!System.IO.File.Exists(path)) return NotFound();
            await TryRecordActivityAsync(id,"View",cancellationToken);
            return PhysicalFile(path,"application/pdf");
        }

        [HttpPost("upload")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(MaxFileSizeBytes + 65536)]
        public async Task<ActionResult<ApiResponse<ResourceDetailDto>>> UploadResource(
            [FromForm] UploadResourceDto request,
            CancellationToken cancellationToken = default)
        {
            var errors = new List<string>();

            if (request.File == null || request.File.Length <= 0)
            {
                errors.Add("A non-empty file is required.");
            }
            else if (request.File.Length > MaxFileSizeBytes)
            {
                errors.Add($"File size exceeds the maximum allowed limit of {MaxFileSizeBytes} bytes (1 MB).");
            }

            if (string.IsNullOrWhiteSpace(request.Title))
            {
                errors.Add("Title is required.");
            }

            var rawExtension = request.File != null ? Path.GetExtension(request.File.FileName) : string.Empty;
            if (string.IsNullOrWhiteSpace(rawExtension) || !AllowedExtensions.Contains(rawExtension))
            {
                errors.Add("Unsupported file type. Only .pdf, .docx, and .pptx files are allowed.");
            }

            if (errors.Count > 0)
            {
                return BadRequest(ApiResponse<ResourceDetailDto>.FailureResult(
                    "Resource upload validation failed.",
                    errors
                ));
            }

            var (callerUserId, _) = GetCallerIdentity();
            if (!callerUserId.HasValue)
                return Unauthorized(ApiResponse<ResourceDetailDto>.FailureResult("Please log in before uploading."));
            var uploaderId = callerUserId.Value;
            var code = request.CourseCode?.Trim().ToUpperInvariant();
            var departmentCode = Campus_Bazaar_v1.Services.DepartmentCodeHelper.NormalizeCode(request.Department?.Split(',')[0]);
            var course = !string.IsNullOrWhiteSpace(code)
                ? await _context.Courses.Include(c => c.Department).FirstOrDefaultAsync(c => c.CourseCode == code, cancellationToken)
                : await _context.Courses.Include(c => c.Department).FirstOrDefaultAsync(c => c.CourseId == request.CourseId, cancellationToken);
            if (course == null)
                return BadRequest(ApiResponse<ResourceDetailDto>.FailureResult("Choose a course from the catalog."));
            if(!await _context.Departments.AnyAsync(d=>d.DepartmentCode==departmentCode,cancellationToken))
                return BadRequest(ApiResponse<ResourceDetailDto>.FailureResult("Choose a valid target department."));
            var uploaderExists = await _context.Users
                .AsNoTracking()
                .AnyAsync(u => u.UserId == uploaderId && u.Role=="Student" && u.AccountStatus=="Active", cancellationToken);

            if (!uploaderExists)
            {
                return BadRequest(ApiResponse<ResourceDetailDto>.FailureResult(
                    "Resource upload validation failed.",
                    new List<string> { $"Invalid uploader user ID {uploaderId}." }
                ));
            }

            byte[] fileBytes;
            await using (var memoryStream = new MemoryStream())
            {
                await request.File!.CopyToAsync(memoryStream, cancellationToken);
                fileBytes = memoryStream.ToArray();
            }

            if (fileBytes.Length == 0 || fileBytes.Length > MaxFileSizeBytes)
            {
                return BadRequest(ApiResponse<ResourceDetailDto>.FailureResult(
                    "Resource upload validation failed.",
                    new List<string> { "Uploaded file is empty or exceeds 1048576 bytes (1 MB)." }
                ));
            }

            if (!IsValidDocumentContent(fileBytes, rawExtension, out var contentValidationError))
            {
                return BadRequest(ApiResponse<ResourceDetailDto>.FailureResult(
                    "Resource upload validation failed.",
                    new List<string> { contentValidationError ?? "Uploaded file content failed document validation." }
                ));
            }

            var sha256Hash = ComputeSha256Hex(fileBytes);
            var existingDuplicate = await _context.Resources
                .AsNoTracking()
                .Where(r => r.FileHash != null && r.FileHash.ToLower() == sha256Hash.ToLower() && r.Status == "Published")
                .Select(r => new { r.ResourceId, r.Title })
                .FirstOrDefaultAsync(cancellationToken);

            if (existingDuplicate != null)
            {
                return BadRequest(ApiResponse<ResourceDetailDto>.FailureResult(
                    "Duplicate resource detected.",
                    new List<string> { $"An identical file already exists (Resource #{existingDuplicate.ResourceId}: {existingDuplicate.Title})." }
                ));
            }

            var normalizedExt = rawExtension.ToLowerInvariant();
            var relativeStorageKey = $"uploads/resources/{Guid.NewGuid():N}{normalizedExt}";
            var physicalFilePath = ResolvePhysicalFilePath(relativeStorageKey);

            if (string.IsNullOrWhiteSpace(physicalFilePath))
            {
                return StatusCode(StatusCodes.Status500InternalServerError, ApiResponse<ResourceDetailDto>.FailureResult(
                    "Unable to resolve target storage path."
                ));
            }

            var directoryPath = Path.GetDirectoryName(physicalFilePath);
            if (!string.IsNullOrWhiteSpace(directoryPath))
            {
                Directory.CreateDirectory(directoryPath);
            }

            await System.IO.File.WriteAllBytesAsync(physicalFilePath, fileBytes, cancellationToken);

            var combinedDescription = BuildCombinedDescription(
                request.Description,
                request.Keywords,
                request.Department,
                request.Category);
            var fileTypeLabel = normalizedExt.TrimStart('.').ToUpperInvariant();

            var entity = new Resource
            {
                Title = request.Title.Trim(),
                Description = combinedDescription,
                StorageKey = relativeStorageKey,
                FileType = fileTypeLabel,
                FileSize = fileBytes.LongLength,
                FileHash = sha256Hash,
                CourseId = course.CourseId,
                TargetDepartmentCode = departmentCode,
                UploadedByUserId = uploaderId,
                Status = "Published",
                CreatedAt = DateTime.UtcNow
            };

            try
            {
                await using var tx=await _context.Database.BeginTransactionAsync(cancellationToken);
                _context.Resources.Add(entity);
                await _context.SaveChangesAsync(cancellationToken);
                _context.ResourceActivities.Add(new ResourceActivity {ResourceId=entity.ResourceId,UserId=uploaderId,ActivityType="Upload",OccurredAt=entity.CreatedAt});
                await _context.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                if (System.IO.File.Exists(physicalFilePath))
                {
                    try { System.IO.File.Delete(physicalFilePath); } catch { }
                }

                _logger.LogError(ex, "Failed to save uploaded resource metadata to database.");
                return StatusCode(StatusCodes.Status500InternalServerError, ApiResponse<ResourceDetailDto>.FailureResult(
                    "Failed to save resource metadata to database."
                ));
            }

            var uploaderName = await _context.Users
                .AsNoTracking()
                .Where(u => u.UserId == uploaderId)
                .Select(u => u.FullName)
                .FirstOrDefaultAsync(cancellationToken) ?? "Unknown";

            var dto = new ResourceDetailDto
            {
                ResourceId = entity.ResourceId,
                Title = entity.Title,
                Description = entity.Description,
                Course = course.CourseName,
                CourseCode = course.CourseCode,
                DepartmentCode = !string.IsNullOrWhiteSpace(request.Department)
                    ? request.Department.Trim()
                    : (course.Department?.DepartmentCode ?? string.Empty),
                FileType = entity.FileType,
                FileSize = entity.FileSize,
                UploaderName = uploaderName,
                UploadedByUserId = entity.UploadedByUserId,
                Status = entity.Status,
                UploadDate = entity.CreatedAt,
                ViewCount = 0,
                DownloadCount = 0
            };

            return CreatedAtAction(
                nameof(GetResourceById),
                new { id = entity.ResourceId },
                ApiResponse<ResourceDetailDto>.SuccessResult(dto, "Resource uploaded successfully.")
            );
        }

        [HttpDelete("{id:int}")]
        public async Task<ActionResult<ApiResponse<object>>> DeleteResource(
            int id,
            CancellationToken cancellationToken = default)
        {
            var (currentUserId, currentUserRole) = GetCallerIdentity();
            if (!currentUserId.HasValue && !string.Equals(currentUserRole, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                return Unauthorized(ApiResponse<object>.FailureResult(
                    "Authentication is required to delete a resource."
                ));
            }

            var resource = await _context.Resources
                .FirstOrDefaultAsync(r => r.ResourceId == id, cancellationToken);

            if (resource == null)
            {
                return NotFound(ApiResponse<object>.FailureResult(
                    $"Resource with ID {id} was not found."
                ));
            }

            var isAdmin = string.Equals(currentUserRole, "Admin", StringComparison.OrdinalIgnoreCase);
            var isOwner = currentUserId.HasValue && resource.UploadedByUserId == currentUserId.Value;

            if (!isAdmin && !isOwner)
            {
                return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.FailureResult(
                    "You do not have permission to delete this resource."
                ));
            }

            var physicalPath = ResolvePhysicalFilePath(resource.StorageKey);

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                _context.Resources.Remove(resource);
                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync(cancellationToken);
                _logger.LogError(ex, "Failed to delete database record for ResourceId {ResourceId}.", id);
                return StatusCode(StatusCodes.Status500InternalServerError, ApiResponse<object>.FailureResult(
                    "Failed to delete the resource record."
                ));
            }

            if (!string.IsNullOrWhiteSpace(physicalPath) && System.IO.File.Exists(physicalPath))
            {
                try
                {
                    System.IO.File.Delete(physicalPath);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Database record deleted for ResourceId {ResourceId}, but physical file cleanup failed at {Path}.", id, physicalPath);
                }
            }

            return Ok(ApiResponse<object>.SuccessResult(
                new { ResourceId = id },
                "Resource deleted successfully."
            ));
        }

        private async Task<List<ResourceResponseDto>> QueryPublishedResourcesAsync(
            string? searchTerm,
            int? courseId,
            string? departmentCode,
            string? fileType,
            string? sortBy,
            CancellationToken cancellationToken)
        {
            IQueryable<Resource> query = _context.Resources
                .AsNoTracking()
                .Where(r => r.Status == "Published");

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim().ToLowerInvariant();
                query = query.Where(r =>
                    r.Title.ToLower().Contains(term) ||
                    (r.Description != null && r.Description.ToLower().Contains(term)) ||
                    (r.Course != null && (r.Course.CourseName.ToLower().Contains(term) || r.Course.CourseCode.ToLower().Contains(term))));
            }

            if (courseId.HasValue && courseId.Value > 0)
            {
                query = query.Where(r => r.CourseId == courseId.Value);
            }

            if (!string.IsNullOrWhiteSpace(departmentCode))
            {
                var dept = Campus_Bazaar_v1.Services.DepartmentCodeHelper.NormalizeCode(departmentCode);
                query = query.Where(r =>
                    r.TargetDepartmentCode == dept ||
                    (r.TargetDepartmentCode == null && r.Course != null &&
                    r.Course.Department != null && r.Course.Department.DepartmentCode == dept));
            }

            if (!string.IsNullOrWhiteSpace(fileType))
            {
                var type = fileType.Trim().ToUpperInvariant();
                query = query.Where(r => r.FileType == type);
            }

            query = (sortBy ?? "newest").Trim().ToLowerInvariant() switch
            {
                "oldest" => query.OrderBy(r => r.CreatedAt),
                "title" => query.OrderBy(r => r.Title),
                _ => query.OrderByDescending(r => r.CreatedAt)
            };

            return await query
                .Select(r => new ResourceResponseDto
                {
                    ResourceId = r.ResourceId,
                    CourseCode = r.Course != null ? r.Course.CourseCode : "",
                    DepartmentCode = r.TargetDepartmentCode ?? (r.Course != null && r.Course.Department != null ? r.Course.Department.DepartmentCode : ""),
                    Description = r.Description,
                    UploaderName = r.Uploader != null ? r.Uploader.FullName : "",
                    FileSize = r.FileSize,
                    DownloadCount = _context.ResourceActivities.Count(a => a.ResourceId == r.ResourceId && a.ActivityType == "Download"),
                    Title = r.Title,
                    Course = r.Course != null ? r.Course.CourseName : "Unassigned",
                    FileType = r.FileType,
                    UploadDate = r.CreatedAt
                })
                .ToListAsync(cancellationToken);
        }

        private static bool IsValidDocumentContent(byte[] bytes, string extension, out string? error)
        {
            error = null;
            var ext = extension.ToLowerInvariant();

            if (ext == ".pdf")
            {
                var header = Encoding.ASCII.GetString(bytes.Take(Math.Min(bytes.Length, 8)).ToArray());
                if (!header.StartsWith("%PDF-", StringComparison.Ordinal))
                {
                    error = "Invalid PDF file signature.";
                    return false;
                }

                var contentSample = Encoding.Latin1.GetString(bytes);
                if (!contentSample.Contains("/Font", StringComparison.Ordinal) &&
                    !contentSample.Contains("BT", StringComparison.Ordinal))
                {
                    error = "Scanned or image-only PDF files without extractable text are not allowed.";
                    return false;
                }

                return true;
            }

            if (ext == ".docx" || ext == ".pptx")
            {
                var isZip = bytes.Length >= 4 &&
                    bytes[0] == 0x50 && bytes[1] == 0x4B && bytes[2] == 0x03 && bytes[3] == 0x04;

                if (!isZip)
                {
                    error = $"Invalid {ext} document package format.";
                    return false;
                }

                return true;
            }

            error = "Unsupported document format.";
            return false;
        }

        private static string ComputeSha256Hex(byte[] bytes)
        {
            var hashBytes = SHA256.HashData(bytes);
            return Convert.ToHexString(hashBytes).ToLowerInvariant();
        }

        private static string? BuildCombinedDescription(
            string? description,
            string? keywords,
            string? department,
            string? category)
        {
            var parts = new List<string>();

            if (!string.IsNullOrWhiteSpace(description))
            {
                parts.Add(description.Trim());
            }
            if (!string.IsNullOrWhiteSpace(keywords))
            {
                parts.Add($"Keywords: {keywords.Trim()}");
            }
            if (!string.IsNullOrWhiteSpace(category))
            {
                parts.Add($"Category: {category.Trim()}");
            }
            if (!string.IsNullOrWhiteSpace(department))
            {
                parts.Add($"Department: {department.Trim()}");
            }

            return parts.Count > 0 ? string.Join(" | ", parts) : null;
        }

        private (int? UserId, string? Role) GetCallerIdentity()
        {
            int? userId = null;
            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
            if (int.TryParse(userIdClaim, out var parsedClaimId))
            {
                userId = parsedClaimId;
            }
            var role = User.FindFirstValue(ClaimTypes.Role);
            return (userId, role);
        }

        private string? ResolvePhysicalFilePath(string storageKey)
        {
            if (string.IsNullOrWhiteSpace(storageKey))
            {
                return null;
            }

            var sanitizedRelative = storageKey
                .Trim()
                .TrimStart('/', '\\')
                .Replace('/', Path.DirectorySeparatorChar)
                .Replace('\\', Path.DirectorySeparatorChar);

            var storageRoot = _configuration["Storage:RootPath"] ?? Path.Combine("Storage", "Resources");
            var baseDirectory = Path.IsPathRooted(storageRoot)
                ? Path.GetFullPath(storageRoot)
                : Path.GetFullPath(Path.Combine(_environment.ContentRootPath, storageRoot));

            var candidatePath = Path.IsPathRooted(storageKey)
                ? Path.GetFullPath(storageKey)
                : Path.GetFullPath(Path.Combine(baseDirectory, sanitizedRelative));

            if (!System.IO.File.Exists(candidatePath) && !Path.IsPathRooted(storageKey))
            {
                var contentRootCandidate = Path.GetFullPath(Path.Combine(_environment.ContentRootPath, sanitizedRelative));
                if (System.IO.File.Exists(contentRootCandidate))
                {
                    candidatePath = contentRootCandidate;
                }
            }

            var contentRootFull = Path.GetFullPath(_environment.ContentRootPath);
            if (!candidatePath.StartsWith(baseDirectory.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return candidatePath;
        }

        private static string BuildSafeDownloadFileName(string title, string fileType, string fullPath)
        {
            var extension = Path.GetExtension(fullPath);
            if (string.IsNullOrWhiteSpace(extension) && !string.IsNullOrWhiteSpace(fileType))
            {
                extension = "." + fileType.Trim().TrimStart('.').ToLowerInvariant();
            }

            var safeBaseName = string.IsNullOrWhiteSpace(title) ? "resource" : title.Trim();
            foreach (var invalidChar in Path.GetInvalidFileNameChars())
            {
                safeBaseName = safeBaseName.Replace(invalidChar, '_');
            }

            if (!string.IsNullOrWhiteSpace(extension) &&
                !safeBaseName.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            {
                safeBaseName += extension;
            }

            return safeBaseName;
        }

        private static string ResolveContentType(string fileName, string fileType)
        {
            var provider = new FileExtensionContentTypeProvider();
            if (provider.TryGetContentType(fileName, out var contentType))
            {
                return contentType;
            }

            return (fileType ?? string.Empty).Trim().ToUpperInvariant() switch
            {
                "PDF" => "application/pdf",
                "DOCX" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                "PPTX" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
                "TXT" => "text/plain",
                _ => "application/octet-stream"
            };
        }

        private async Task TryRecordActivityAsync(int resourceId, string activityType, CancellationToken cancellationToken)
        {
            var (userId, _) = GetCallerIdentity();
            // Count authenticated actions only; do not fabricate anonymous student activity.
            if(!userId.HasValue || !await _context.Users.AnyAsync(u=>u.UserId==userId && u.AccountStatus=="Active" && u.Role=="Student",cancellationToken)) return;
            _context.ResourceActivities.Add(new ResourceActivity {ResourceId=resourceId,UserId=userId,ActivityType=activityType,OccurredAt=DateTime.UtcNow});
            await _context.SaveChangesAsync(cancellationToken);
        }

        private async Task<(int Views, int Downloads)> TryGetActivityCountsAsync(int resourceId, CancellationToken cancellationToken)
        {
            var views=await _context.ResourceActivities.CountAsync(x=>x.ResourceId==resourceId && x.ActivityType=="View",cancellationToken);
            var downloads=await _context.ResourceActivities.CountAsync(x=>x.ResourceId==resourceId && x.ActivityType=="Download",cancellationToken);
            return (views,downloads);
        }
        public class RateResourceRequestDto
        {
            public int Rating { get; set; }
            public string Comment { get; set; } = string.Empty;
        }

        [HttpPost("{id:int}/rate")]
        public async Task<ActionResult<ApiResponse<object>>> RateResource(
            int id,
            [FromBody] RateResourceRequestDto request,
            CancellationToken cancellationToken = default)
        {
            if (request == null || request.Rating < 1 || request.Rating > 5)
            {
                return BadRequest(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Rating must be between 1 and 5.",
                    Errors = new List<string> { "Invalid rating value." }
                });
            }

            var cleanComment = (request.Comment ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(cleanComment))
            {
                return BadRequest(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Comment cannot be empty.",
                    Errors = new List<string> { "Comment is required." }
                });
            }

            var exists = await _context.Resources
                .AnyAsync(r => r.ResourceId == id, cancellationToken);

            if (!exists)
            {
                return NotFound(new ApiResponse<object>
                {
                    Success = false,
                    Message = $"Resource {id} not found."
                });
            }

            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
            if (string.IsNullOrWhiteSpace(userIdClaim)) return Unauthorized(ApiResponse<object>.FailureResult("Login required to rate a resource."));
            int? userId = int.TryParse(userIdClaim, out var parsedUserId) ? parsedUserId : null;
            var reviewerName = User.Identity?.Name
                ?? User.FindFirstValue(ClaimTypes.GivenName)
                ?? User.FindFirstValue("name")
                ?? "Student";

            var item = new ResourceRating
            {
                ResourceId = id,
                UserId = userId,
                ReviewerName = reviewerName,
                Rating = request.Rating,
                Comment = cleanComment,
                CreatedAt = DateTime.UtcNow
            };

            _context.ResourceRatings.Add(item);
            await _context.SaveChangesAsync(cancellationToken);

            return Ok(new ApiResponse<object>
            {
                Success = true,
                Message = "Review saved successfully.",
                Data = new
                {
                    ratingId = item.RatingId,
                    resourceId = item.ResourceId,
                    reviewerName = item.ReviewerName,
                    rating = item.Rating,
                    comment = item.Comment,
                    createdAt = item.CreatedAt
                }
            });
        }

        [HttpGet("{id:int}/ratings")]
        public async Task<ActionResult<ApiResponse<object>>> GetResourceRatings(
            int id,
            CancellationToken cancellationToken = default)
        {
            var reviews = await _context.ResourceRatings
                .AsNoTracking()
                .Where(rr => rr.ResourceId == id)
                .OrderByDescending(rr => rr.CreatedAt)
                .Select(rr => new
                {
                    ratingId = rr.RatingId,
                    resourceId = rr.ResourceId,
                    reviewerName = rr.ReviewerName,
                    rating = rr.Rating,
                    comment = rr.Comment,
                    createdAt = rr.CreatedAt
                })
                .ToListAsync(cancellationToken);

            var averageRating = reviews.Count > 0 ? Math.Round(reviews.Average(r => r.rating), 1) : 0.0;

            return Ok(new ApiResponse<object>
            {
                Success = true,
                Message = "Ratings retrieved successfully.",
                Data = new
                {
                    averageRating,
                    totalCount = reviews.Count,
                    reviews
                }
            });
        }
    }
}