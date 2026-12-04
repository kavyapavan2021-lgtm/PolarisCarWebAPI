using Car.Api.Domain;

namespace Car.Api.Contracts;

public sealed record LoginRequest(string Username, string Password);

public sealed record AuthUserResponse(Guid Id, string Username, string DisplayName, string Email, IReadOnlyList<string> Roles);

public sealed record LoginResponse(string Token, DateTimeOffset ExpiresAtUtc, AuthUserResponse User);

public sealed record CreateCarRequest(
    string Title,
    string Description,
    CarSource Source,
    CarSeverity Severity,
    string Plant,
    string? Line,
    string? PartNumber,
    Guid? OwnerId,
    Guid? ApproverId,
    DateOnly? DueDate);

public sealed record UpdateCarRequest(
    string? Title,
    string? Description,
    CarSource? Source,
    CarSeverity? Severity,
    string? Plant,
    string? Line,
    string? PartNumber,
    Guid? OwnerId,
    Guid? ApproverId,
    DateOnly? DueDate,
    string? ConcurrencyToken);

public sealed record TransitionCarRequest(
    CarStatus ToStatus,
    string? Comment,
    string? ContainmentAction,
    string? RootCause,
    string? CorrectiveActionPlan,
    string? VerificationNotes,
    string? ConcurrencyToken);

public sealed record UserSummaryResponse(Guid Id, string Username, string DisplayName, string Email, IReadOnlyList<string> Roles);

public sealed record DashboardSummaryResponse(
    IReadOnlyDictionary<string, int> StatusCounts,
    IReadOnlyDictionary<string, int> SeverityCounts,
    int OverdueCount,
    int TotalOpenCount);

public sealed record CarAttachmentResponse(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Sha256,
    string UploadedByName,
    DateTimeOffset UploadedAtUtc,
    bool IsDeleted);

public sealed record CarAuditEntryResponse(
    Guid Id,
    DateTimeOffset TimestampUtc,
    string UserName,
    string UserEmail,
    string Action,
    string? FieldName,
    string? OldValue,
    string? NewValue,
    string? Comment);

public sealed record CarListItemResponse(
    Guid Id,
    string Number,
    string Title,
    CarStatus Status,
    CarSeverity Severity,
    string Plant,
    string? OwnerName,
    string? ApproverName,
    DateOnly? DueDate,
    bool IsOverdue,
    string ConcurrencyToken,
    int AttachmentCount);

public sealed record CarDetailResponse(
    Guid Id,
    string Number,
    string Title,
    string Description,
    CarSource Source,
    CarSeverity Severity,
    string Plant,
    string? Line,
    string? PartNumber,
    CarStatus Status,
    DateOnly? DueDate,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ClosedAtUtc,
    Guid InitiatorId,
    string InitiatorName,
    Guid? OwnerId,
    string? OwnerName,
    Guid? ApproverId,
    string? ApproverName,
    string? ContainmentAction,
    string? RootCause,
    string? CorrectiveActionPlan,
    string? VerificationNotes,
    string ConcurrencyToken,
    IReadOnlyList<CarAttachmentResponse> Attachments,
    IReadOnlyList<CarAuditEntryResponse> AuditHistory);
