using CampusFix.Server.Data.Entities;
using System.Text.Json.Serialization;

namespace CampusFix.Server.Endpoints;

public record CampusMapReportDto(int Id, string Title, string Category, IssueStatus Status,
    string? Building, string? Room, double? Latitude, double? Longitude, bool IsMine);

// Departments
public record DepartmentDto(int Id, string Name, string? Description);
public record CreateDepartmentRequest(string Name, string? Description);
public record UpdateDepartmentRequest(string Name, string? Description);

// Locations
public record LocationDto(int Id, string Name, string BuildingCode, decimal? Latitude, decimal? Longitude);
public record CreateLocationRequest(string Name, string BuildingCode, decimal Latitude, decimal Longitude);
public record UpdateLocationRequest(string Name, string BuildingCode, decimal Latitude, decimal Longitude);

// Categories
public record CategoryDto(int Id, string Name, string? Description, int DefaultDepartmentId, string DefaultDepartmentName);
public record CreateCategoryRequest(string Name, string? Description, int DefaultDepartmentId);
public record UpdateCategoryRequest(string Name, string? Description, int DefaultDepartmentId);

// Users
public record UserProfileDto(
    string Id,
    string? Email,
    string? FirstName,
    string? LastName,
    string? DisplayName,
    int? DepartmentId,
    string? DepartmentName,
    IReadOnlyList<string> Roles,
    DateTimeOffset CreatedAt);

public record UpdateMyProfileRequest(string? FirstName, string? LastName, string? DisplayName, int? DepartmentId);
public record UpdateUserRoleRequest(string Role, int? DepartmentId);
public record TechnicianDto(string Id, string Name);
public record TechnicianCandidateDto(string Id, string Name, string Email);

// Issues
public record IssuePhotoDto(int Id, string ObjectKey, string Url, string ContentType, DateTimeOffset CreatedAt, string? FileName);

public record IssueSummaryDto(
    int Id,
    string Title,
    string Description,
    string? PhotoUrl,
    IssueStatus Status,
    IssuePriority? Priority,
    string ReporterId,
    string ReporterName,
    int CategoryId,
    string CategoryName,
    int? LocationId,
    string? LocationName,
    string? SpecificLocationDetails,
    string? Asset,
    int UpvoteCount,
    bool HasUpvoted,
    int CommentCount,
    int PhotoCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    double? Latitude,
    double? Longitude,
    string? TechnicianId,
    string? TechnicianName,
    DateTimeOffset? CompletedAt,
    string? CompletionNotes);

public record IssueDetailDto(
    int Id,
    string Title,
    string Description,
    string? PhotoUrl,
    IssueStatus Status,
    IssuePriority? Priority,
    string ReporterId,
    string ReporterName,
    int CategoryId,
    string CategoryName,
    int? LocationId,
    string? LocationName,
    string? SpecificLocationDetails,
    string? Asset,
    int UpvoteCount,
    bool HasUpvoted,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<IssuePhotoDto> Photos,
    IReadOnlyList<CommentDto> Comments,
    IReadOnlyList<AssignmentDto> Assignments,
    IReadOnlyList<StatusLogDto> StatusLogs,
    double? Latitude,
    double? Longitude,
    string? TechnicianId,
    string? TechnicianName,
    DateTimeOffset? CompletedAt,
    string? CompletionNotes);

public record CreateIssueRequest(
    string Title,
    string Description,
    int CategoryId,
    int? LocationId,
    string? SpecificLocationDetails,
    string? Asset,
    string? PhotoUrl,
    IssuePriority? Priority,
    double? Latitude = null,
    double? Longitude = null);

public record UpdateIssueRequest(
    string Title,
    string Description,
    int CategoryId,
    int? LocationId,
    string? SpecificLocationDetails,
    string? Asset,
    string? PhotoUrl,
    IssuePriority? Priority)
{
    // Older clients omit both fields when editing other report details.
    public double? Latitude { get; init { field = value; HasLatitude = true; } }
    public double? Longitude { get; init { field = value; HasLongitude = true; } }
    [JsonIgnore] public bool HasLatitude { get; private set; }
    [JsonIgnore] public bool HasLongitude { get; private set; }
}

public sealed class UpdateIssueManagementRequest
{
    public string? TechnicianId { get; init { field = value; HasTechnicianId = true; } }
    public IssuePriority? Priority { get; init { field = value; HasPriority = true; } }
    public IssueStatus? Status { get; init { field = value; HasStatus = true; } }
    public string? Asset { get; init { field = value; HasAsset = true; } }

    [JsonIgnore] public bool HasTechnicianId { get; private set; }
    [JsonIgnore] public bool HasPriority { get; private set; }
    [JsonIgnore] public bool HasStatus { get; private set; }
    [JsonIgnore] public bool HasAsset { get; private set; }
}

public record UpdateIssueStatusRequest(IssueStatus Status);
public record CampusReportDetailDto(int Id, string Title, string Description, string Category, string? Building,
    double? Latitude, double? Longitude, DateTimeOffset CreatedAt, IssueStatus Status, IssuePriority? Priority,
    int UpvoteCount, bool HasUpvoted, string? Room, string? Technician, string? Asset, DateTimeOffset UpdatedAt,
    List<CampusReportPhotoDto> Photos);
public record CampusReportPhotoDto(int Id, string Url, string FileName);
public record SetUpvoteRequest(bool HasUpvoted);
public record UpvoteResponse(int IssueId, int UpvoteCount, bool HasUpvoted, IssuePriority? Priority);

// Comments
public record CommentDto(
    int Id,
    int IssueId,
    string UserId,
    string AuthorName,
    string CommentText,
    bool IsStaffOnly,
    DateTimeOffset CreatedAt,
    string? AuthorRole);

public record CreateCommentRequest(string CommentText, bool IsStaffOnly = false);

// Assignments
public record AssignmentDto(
    int Id,
    int IssueId,
    string TechnicianId,
    string TechnicianName,
    string AssignedById,
    string AssignedByName,
    DateTimeOffset AssignedAt);

public record CreateAssignmentRequest(string TechnicianId);

// Status Logs
public record StatusLogDto(
    int Id,
    int IssueId,
    string ChangedById,
    string ChangedByName,
    IssueStatus OldStatus,
    IssueStatus NewStatus,
    DateTimeOffset ChangedAt);

// Uploads
public record UploadResponse(string Key, string Url);
public record IdResponse(int Id);
