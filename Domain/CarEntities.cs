namespace Car.Api.Domain;

public enum CarSource
{
    InternalAudit,
    CustomerComplaint,
    ProductionNonconformance,
    Supplier
}

public enum CarSeverity
{
    Low,
    Medium,
    High,
    Critical
}

public enum CarStatus
{
    Draft,
    Open,
    Containment,
    RootCauseAnalysis,
    CorrectiveAction,
    Verification,
    Closed,
    Cancelled
}

public static class CarRoles
{
    public const string Initiator = "Car.Initiator";
    public const string Owner = "Car.Owner";
    public const string Approver = "Car.Approver";

    public static readonly string[] All = [Initiator, Owner, Approver];
}

public sealed class AppUser
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Username { get; set; }
    public required string DisplayName { get; set; }
    public required string Email { get; set; }
    public required string PasswordHash { get; set; }
    public List<UserRole> Roles { get; set; } = [];
}

public sealed class UserRole
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public required string RoleName { get; set; }
}

public sealed class CarSequence
{
    public int Id { get; set; }
    public int NextNumber { get; set; }
}

public sealed class CarCase
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Number { get; set; }
    public required string Title { get; set; }
    public required string Description { get; set; }
    public CarSource Source { get; set; }
    public CarSeverity Severity { get; set; }
    public required string Plant { get; set; }
    public string? Line { get; set; }
    public string? PartNumber { get; set; }
    public Guid InitiatorId { get; set; }
    public AppUser Initiator { get; set; } = null!;
    public Guid? OwnerId { get; set; }
    public AppUser? Owner { get; set; }
    public Guid? ApproverId { get; set; }
    public AppUser? Approver { get; set; }
    public DateOnly? DueDate { get; set; }
    public string? ContainmentAction { get; set; }
    public string? RootCause { get; set; }
    public string? CorrectiveActionPlan { get; set; }
    public string? VerificationNotes { get; set; }
    public CarStatus Status { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? ClosedAtUtc { get; set; }
    public string RowVersion { get; set; } = Guid.NewGuid().ToString("N");
    public List<CarAttachment> Attachments { get; set; } = [];
    public List<CarAuditHistory> AuditHistory { get; set; } = [];
}

public sealed class CarAttachment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CarCaseId { get; set; }
    public CarCase CarCase { get; set; } = null!;
    public required string FileName { get; set; }
    public required string ContentType { get; set; }
    public long SizeBytes { get; set; }
    public required string Sha256 { get; set; }
    public required byte[] Content { get; set; }
    public Guid UploadedById { get; set; }
    public required string UploadedByName { get; set; }
    public DateTimeOffset UploadedAtUtc { get; set; }
    public Guid? DeletedById { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
    public bool IsDeleted { get; set; }
}

public sealed class CarAuditHistory
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CarCaseId { get; set; }
    public CarCase CarCase { get; set; } = null!;
    public DateTimeOffset TimestampUtc { get; set; }
    public Guid UserId { get; set; }
    public required string UserName { get; set; }
    public required string UserEmail { get; set; }
    public required string Action { get; set; }
    public string? FieldName { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string? Comment { get; set; }
}
