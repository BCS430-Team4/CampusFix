using CampusFix.Server.Data.Entities;

namespace CampusFix.Server.Endpoints;

// Departments
public record DepartmentDto(int Id, string Name, string? Description);
public record CreateDepartmentRequest(string Name, string? Description);
public record UpdateDepartmentRequest(string Name, string? Description);

// Locations
public record LocationDto(int Id, string Name, string BuildingCode, decimal Latitude, decimal Longitude);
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

// Issues
public record IssuePhotoDto(int Id, string ObjectKey, string Url, string ContentType, DateTimeOffset CreatedAt);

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
    DateTimeOffset UpdatedAt);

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
    IReadOnlyList<StatusLogDto> StatusLogs);

public record CreateIssueRequest(
    string Title,
    string Description,
    int CategoryId,
    int? LocationId,
    string? SpecificLocationDetails,
    string? Asset,
    string? PhotoUrl,
    IssuePriority? Priority);

public record UpdateIssueRequest(
    string Title,
    string Description,
    int CategoryId,
    int? LocationId,
    string? SpecificLocationDetails,
    string? Asset,
    string? PhotoUrl,
    IssuePriority? Priority);

public record UpdateIssueStatusRequest(IssueStatus Status);
public record UpvoteResponse(int IssueId, int UpvoteCount, bool HasUpvoted);

// Comments
public record CommentDto(
    int Id,
    int IssueId,
    string UserId,
    string AuthorName,
    string CommentText,
    bool IsStaffOnly,
    DateTimeOffset CreatedAt);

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
