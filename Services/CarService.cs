using Microsoft.EntityFrameworkCore;
using Car.Api.Contracts;
using Car.Api.Data;
using Car.Api.Domain;

namespace Car.Api.Services;

public sealed class CarService
{
    private readonly CarDbContext _dbContext;
    private readonly CurrentUserService _currentUserService;
    private readonly AttachmentValidationService _attachmentValidationService;

    public CarService(
        CarDbContext dbContext,
        CurrentUserService currentUserService,
        AttachmentValidationService attachmentValidationService)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _attachmentValidationService = attachmentValidationService;
    }

    public async Task<CarDetailResponse> CreateAsync(CreateCarRequest request, CancellationToken cancellationToken)
    {
        _currentUserService.EnsureCarAccess();
        EnsureRole(CarRoles.Initiator);
        ValidateCreateRequest(request);

        var initiator = await GetRequiredUserAsync(_currentUserService.UserId, cancellationToken);
        var owner = await ResolveAssignedUserAsync(request.OwnerId, CarRoles.Owner, nameof(request.OwnerId), cancellationToken);
        var approver = await ResolveAssignedUserAsync(request.ApproverId, CarRoles.Approver, nameof(request.ApproverId), cancellationToken);

        if (request.DueDate is not null && request.DueDate.Value < DateOnly.FromDateTime(DateTime.UtcNow.Date))
        {
            throw new HttpProblemException(StatusCodes.Status400BadRequest, "Invalid due date", "Due date must be today or later.");
        }

        var sequence = await _dbContext.CarSequences.SingleAsync(item => item.Id == 1, cancellationToken);
        var year = DateTime.UtcNow.Year;
        var car = new CarCase
        {
            Number = $"CAR-{year}-{sequence.NextNumber:0000}",
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Source = request.Source,
            Severity = request.Severity,
            Plant = request.Plant.Trim(),
            Line = NormalizeOptional(request.Line),
            PartNumber = NormalizeOptional(request.PartNumber),
            InitiatorId = initiator.Id,
            OwnerId = owner?.Id,
            ApproverId = approver?.Id,
            DueDate = request.DueDate,
            Status = CarStatus.Draft,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        sequence.NextNumber++;
        AddAudit(car, initiator, "Created", comment: "Draft CAR created.");
        _dbContext.Cars.Add(car);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return await GetByIdAsync(car.Id, cancellationToken);
    }

    public async Task<IReadOnlyList<CarListItemResponse>> ListAsync(string? status, string? severity, string? plant, string? search, bool? overdue, CancellationToken cancellationToken)
    {
        _currentUserService.EnsureCarAccess();
        var today = DateOnly.FromDateTime(DateTime.UtcNow.Date);

        IQueryable<CarCase> query = _dbContext.Cars
            .AsNoTracking()
            .Include(car => car.Owner)
            .Include(car => car.Approver)
            .Include(car => car.Attachments);

        if (Enum.TryParse<CarStatus>(status, true, out var parsedStatus))
        {
            query = query.Where(car => car.Status == parsedStatus);
        }

        if (Enum.TryParse<CarSeverity>(severity, true, out var parsedSeverity))
        {
            query = query.Where(car => car.Severity == parsedSeverity);
        }

        if (!string.IsNullOrWhiteSpace(plant))
        {
            var normalizedPlant = plant.Trim().ToLowerInvariant();
            query = query.Where(car => car.Plant.ToLower() == normalizedPlant);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(car => car.Number.Contains(term) || car.Title.Contains(term) || (car.PartNumber != null && car.PartNumber.Contains(term)));
        }

        if (overdue is not null)
        {
            query = query.Where(car => (car.DueDate != null && car.DueDate < today && car.Status != CarStatus.Closed && car.Status != CarStatus.Cancelled) == overdue.Value);
        }

        var cars = await query.OrderByDescending(car => car.CreatedAtUtc).ToListAsync(cancellationToken);
        return cars.Select(car => ToListItem(car, today)).ToList();
    }

    public async Task<CarDetailResponse> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        _currentUserService.EnsureCarAccess();
        var car = await LoadCarQuery(tracking: false)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);

        if (car is null)
        {
            throw new HttpProblemException(StatusCodes.Status404NotFound, "CAR not found", "The requested CAR was not found.");
        }

        return ToDetail(car);
    }

    public async Task<CarDetailResponse> UpdateAsync(Guid id, UpdateCarRequest request, CancellationToken cancellationToken)
    {
        _currentUserService.EnsureCarAccess();
        var car = await LoadCarQuery(tracking: true).SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (car is null)
        {
            throw new HttpProblemException(StatusCodes.Status404NotFound, "CAR not found", "The requested CAR was not found.");
        }

        EnsureConcurrency(car, request.ConcurrencyToken);
        EnsureEditable(car);
        var currentUser = await GetRequiredUserAsync(_currentUserService.UserId, cancellationToken);

        UpdateRequiredField(car, currentUser, nameof(car.Title), car.Title, request.Title, value => car.Title = value!, 200);
        UpdateRequiredField(car, currentUser, nameof(car.Description), car.Description, request.Description, value => car.Description = value!, 4000);
        UpdateRequiredField(car, currentUser, nameof(car.Plant), car.Plant, request.Plant, value => car.Plant = value!, 200);
        UpdateOptionalField(car, currentUser, nameof(car.Line), car.Line, request.Line, value => car.Line = value);
        UpdateOptionalField(car, currentUser, nameof(car.PartNumber), car.PartNumber, request.PartNumber, value => car.PartNumber = value);

        if (request.Source is not null && request.Source.Value != car.Source)
        {
            AddAudit(car, currentUser, "FieldChanged", nameof(car.Source), car.Source.ToString(), request.Source.Value.ToString(), null);
            car.Source = request.Source.Value;
        }

        if (request.Severity is not null && request.Severity.Value != car.Severity)
        {
            AddAudit(car, currentUser, "FieldChanged", nameof(car.Severity), car.Severity.ToString(), request.Severity.Value.ToString(), null);
            car.Severity = request.Severity.Value;
        }

        if (request.OwnerId.HasValue && request.OwnerId.Value != car.OwnerId)
        {
            var owner = await ResolveAssignedUserAsync(request.OwnerId, CarRoles.Owner, nameof(request.OwnerId), cancellationToken);
            AddAudit(car, currentUser, "FieldChanged", nameof(car.OwnerId), car.Owner?.DisplayName, owner?.DisplayName, null);
            car.OwnerId = owner?.Id;
            car.Owner = owner;
        }

        if (request.ApproverId.HasValue && request.ApproverId.Value != car.ApproverId)
        {
            var approver = await ResolveAssignedUserAsync(request.ApproverId, CarRoles.Approver, nameof(request.ApproverId), cancellationToken);
            AddAudit(car, currentUser, "FieldChanged", nameof(car.ApproverId), car.Approver?.DisplayName, approver?.DisplayName, null);
            car.ApproverId = approver?.Id;
            car.Approver = approver;
        }

        if (request.DueDate.HasValue && request.DueDate.Value != car.DueDate)
        {
            if (request.DueDate.Value < DateOnly.FromDateTime(DateTime.UtcNow.Date))
            {
                throw new HttpProblemException(StatusCodes.Status400BadRequest, "Invalid due date", "Due date must be today or later.");
            }

            AddAudit(car, currentUser, "FieldChanged", nameof(car.DueDate), car.DueDate?.ToString("yyyy-MM-dd"), request.DueDate.Value.ToString("yyyy-MM-dd"), null);
            car.DueDate = request.DueDate.Value;
        }

        car.RowVersion = Guid.NewGuid().ToString("N");
        await SaveChangesWithConcurrencyHandlingAsync(cancellationToken);
        return ToDetail(car);
    }

    public async Task<CarDetailResponse> TransitionAsync(Guid id, TransitionCarRequest request, CancellationToken cancellationToken)
    {
        _currentUserService.EnsureCarAccess();
        var car = await LoadCarQuery(tracking: true).SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (car is null)
        {
            throw new HttpProblemException(StatusCodes.Status404NotFound, "CAR not found", "The requested CAR was not found.");
        }

        EnsureConcurrency(car, request.ConcurrencyToken);
        var currentUser = await GetRequiredUserAsync(_currentUserService.UserId, cancellationToken);
        ApplyTransition(car, currentUser, request);
        car.RowVersion = Guid.NewGuid().ToString("N");
        await SaveChangesWithConcurrencyHandlingAsync(cancellationToken);
        return ToDetail(car);
    }

    public async Task<CarAttachmentResponse> AddAttachmentAsync(Guid id, string fileName, string contentType, byte[] content, CancellationToken cancellationToken)
    {
        _currentUserService.EnsureCarAccess();

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var car = await LoadCarQuery(tracking: true).SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
            if (car is null)
            {
                throw new HttpProblemException(StatusCodes.Status404NotFound, "CAR not found", "The requested CAR was not found.");
            }

            EnsureCanModifyAttachments(car);
            _attachmentValidationService.Validate(car, fileName, content);
            var currentUser = await GetRequiredUserAsync(_currentUserService.UserId, cancellationToken);
            var attachment = new CarAttachment
            {
                CarCaseId = car.Id,
                FileName = Path.GetFileName(fileName),
                ContentType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType,
                SizeBytes = content.LongLength,
                Sha256 = _attachmentValidationService.ComputeSha256(content),
                Content = content,
                UploadedById = currentUser.Id,
                UploadedByName = currentUser.DisplayName,
                UploadedAtUtc = DateTimeOffset.UtcNow
            };

            car.Attachments.Add(attachment);
            AddAudit(car, currentUser, "AttachmentAdded", nameof(CarAttachment.FileName), null, attachment.FileName, null);
            car.RowVersion = Guid.NewGuid().ToString("N");

            if (await TrySaveWithConcurrencyRetryAsync(cancellationToken))
            {
                return ToAttachment(attachment);
            }

            if (attempt == 1)
            {
                throw new HttpProblemException(StatusCodes.Status409Conflict, "Concurrency conflict", "This CAR has changed. Reload and try again.");
            }
        }

        throw new InvalidOperationException("Attachment save retry loop completed without a result.");
    }

    public async Task<(CarAttachment Attachment, byte[] Content)> DownloadAttachmentAsync(Guid id, Guid attachmentId, CancellationToken cancellationToken)
    {
        _currentUserService.EnsureCarAccess();
        var attachment = await _dbContext.CarAttachments
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.CarCaseId == id && item.Id == attachmentId && !item.IsDeleted, cancellationToken);

        if (attachment is null)
        {
            throw new HttpProblemException(StatusCodes.Status404NotFound, "Attachment not found", "The requested attachment was not found.");
        }

        return (attachment, attachment.Content);
    }

    public async Task<CarAttachmentResponse> RemoveAttachmentAsync(Guid id, Guid attachmentId, CancellationToken cancellationToken)
    {
        _currentUserService.EnsureCarAccess();

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var car = await LoadCarQuery(tracking: true).SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
            if (car is null)
            {
                throw new HttpProblemException(StatusCodes.Status404NotFound, "CAR not found", "The requested CAR was not found.");
            }

            EnsureCanModifyAttachments(car);
            var attachment = car.Attachments.SingleOrDefault(item => item.Id == attachmentId && !item.IsDeleted);
            if (attachment is null)
            {
                throw new HttpProblemException(StatusCodes.Status404NotFound, "Attachment not found", "The requested attachment was not found.");
            }

            var currentUser = await GetRequiredUserAsync(_currentUserService.UserId, cancellationToken);
            var canDelete = attachment.UploadedById == currentUser.Id || _currentUserService.IsInRole(CarRoles.Approver);
            if (!canDelete)
            {
                throw new HttpProblemException(StatusCodes.Status403Forbidden, "Attachment delete denied", "Only the uploader or an approver can remove this attachment.");
            }

            attachment.IsDeleted = true;
            attachment.DeletedAtUtc = DateTimeOffset.UtcNow;
            attachment.DeletedById = currentUser.Id;
            AddAudit(car, currentUser, "AttachmentRemoved", nameof(CarAttachment.FileName), attachment.FileName, null, null);
            car.RowVersion = Guid.NewGuid().ToString("N");

            if (await TrySaveWithConcurrencyRetryAsync(cancellationToken))
            {
                return ToAttachment(attachment);
            }

            if (attempt == 1)
            {
                throw new HttpProblemException(StatusCodes.Status409Conflict, "Concurrency conflict", "This CAR has changed. Reload and try again.");
            }
        }

        throw new InvalidOperationException("Attachment save retry loop completed without a result.");
    }

    public async Task<DashboardSummaryResponse> GetSummaryAsync(CancellationToken cancellationToken)
    {
        _currentUserService.EnsureCarAccess();
        var today = DateOnly.FromDateTime(DateTime.UtcNow.Date);
        var cars = await _dbContext.Cars.AsNoTracking().ToListAsync(cancellationToken);
        var statusCounts = Enum.GetNames<CarStatus>().ToDictionary(name => name, _ => 0);
        var severityCounts = Enum.GetNames<CarSeverity>().ToDictionary(name => name, _ => 0);

        foreach (var car in cars)
        {
            statusCounts[car.Status.ToString()]++;
            severityCounts[car.Severity.ToString()]++;
        }

        var overdueCount = cars.Count(car => car.DueDate is not null && car.DueDate < today && car.Status is not CarStatus.Closed and not CarStatus.Cancelled);
        var totalOpen = cars.Count(car => car.Status is not CarStatus.Closed and not CarStatus.Cancelled);
        return new DashboardSummaryResponse(statusCounts, severityCounts, overdueCount, totalOpen);
    }

    private IQueryable<CarCase> LoadCarQuery(bool tracking)
    {
        var query = tracking ? _dbContext.Cars : _dbContext.Cars.AsNoTracking();
        return query
            .Include(car => car.Initiator)
            .Include(car => car.Owner)
            .Include(car => car.Approver)
            .Include(car => car.Attachments)
            .Include(car => car.AuditHistory.OrderByDescending(item => item.TimestampUtc));
    }

    private async Task<AppUser> GetRequiredUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await _dbContext.Users.Include(item => item.Roles).SingleOrDefaultAsync(item => item.Id == userId, cancellationToken);
        if (user is null)
        {
            throw new HttpProblemException(StatusCodes.Status401Unauthorized, "Authentication required", "The current user could not be resolved.");
        }

        return user;
    }

    private async Task<AppUser?> ResolveAssignedUserAsync(Guid? userId, string requiredRole, string fieldName, CancellationToken cancellationToken)
    {
        if (!userId.HasValue)
        {
            return null;
        }

        var user = await _dbContext.Users.Include(item => item.Roles).SingleOrDefaultAsync(item => item.Id == userId.Value, cancellationToken);
        if (user is null)
        {
            throw new HttpProblemException(StatusCodes.Status400BadRequest, "Invalid assignment", $"{fieldName} does not reference an existing user.");
        }

        if (!user.Roles.Any(role => role.RoleName == requiredRole))
        {
            throw new HttpProblemException(StatusCodes.Status400BadRequest, "Invalid assignment", $"Selected user for {fieldName} must have role {requiredRole}.");
        }

        return user;
    }

    private void ValidateCreateRequest(CreateCarRequest request)
    {
        ValidateRequiredText(request.Title, 200, "Invalid title", "Title is required and must be 200 characters or fewer.");
        ValidateRequiredText(request.Description, 4000, "Invalid description", "Description is required and must be 4000 characters or fewer.");
        ValidateRequiredText(request.Plant, 200, "Invalid plant", "Plant is required and must be 200 characters or fewer.");
    }

    private static void ValidateRequiredText(string? value, int maxLength, string title, string detail)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > maxLength)
        {
            throw new HttpProblemException(StatusCodes.Status400BadRequest, title, detail);
        }
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private void EnsureRole(string role)
    {
        if (!_currentUserService.IsInRole(role))
        {
            throw new HttpProblemException(StatusCodes.Status403Forbidden, "Access denied", $"Role {role} is required.");
        }
    }

    private void EnsureEditable(CarCase car)
    {
        if (car.Status is CarStatus.Closed or CarStatus.Cancelled)
        {
            throw new HttpProblemException(StatusCodes.Status409Conflict, "CAR locked", "Closed or cancelled CARs cannot be edited.");
        }
    }

    private void EnsureCanModifyAttachments(CarCase car)
    {
        if (car.Status is CarStatus.Closed or CarStatus.Cancelled)
        {
            throw new HttpProblemException(StatusCodes.Status409Conflict, "Attachments read-only", "Closed or cancelled CARs are read-only.");
        }

        var isAllowed = car.InitiatorId == _currentUserService.UserId || car.OwnerId == _currentUserService.UserId || _currentUserService.IsInRole(CarRoles.Approver);
        if (!isAllowed)
        {
            throw new HttpProblemException(StatusCodes.Status403Forbidden, "Attachment access denied", "Only the initiator, owner or approver can modify attachments.");
        }
    }

    private static void EnsureConcurrency(CarCase car, string? token)
    {
        if (string.IsNullOrWhiteSpace(token) || !string.Equals(car.RowVersion, token, StringComparison.Ordinal))
        {
            throw new HttpProblemException(StatusCodes.Status409Conflict, "Concurrency conflict", "This CAR has changed. Reload and try again.");
        }
    }

    private void UpdateRequiredField(CarCase car, AppUser currentUser, string fieldName, string currentValue, string? newValue, Action<string?> apply, int maxLength)
    {
        if (newValue is null)
        {
            return;
        }

        ValidateRequiredText(newValue, maxLength, $"Invalid {fieldName}", $"{fieldName} must be non-empty and within the allowed length.");
        var normalized = newValue.Trim();
        if (normalized == currentValue)
        {
            return;
        }

        AddAudit(car, currentUser, "FieldChanged", fieldName, currentValue, normalized, null);
        apply(normalized);
    }

    private void UpdateOptionalField(CarCase car, AppUser currentUser, string fieldName, string? currentValue, string? newValue, Action<string?> apply)
    {
        if (newValue is null)
        {
            return;
        }

        var normalized = NormalizeOptional(newValue);
        if (normalized == currentValue)
        {
            return;
        }

        AddAudit(car, currentUser, "FieldChanged", fieldName, currentValue, normalized, null);
        apply(normalized);
    }

    private void ApplyTransition(CarCase car, AppUser currentUser, TransitionCarRequest request)
    {
        switch (car.Status, request.ToStatus)
        {
            case (CarStatus.Draft, CarStatus.Open):
                EnsureRole(CarRoles.Initiator);
                if (car.InitiatorId != currentUser.Id)
                {
                    throw new HttpProblemException(StatusCodes.Status403Forbidden, "Transition denied", "Only the initiator can open this CAR.");
                }

                if (car.OwnerId is null || car.ApproverId is null || car.DueDate is null)
                {
                    throw new HttpProblemException(StatusCodes.Status400BadRequest, "Missing assignment", "Owner, approver, and due date are required before opening the CAR.");
                }

                Transition(car, currentUser, request.ToStatus, request.Comment);
                return;

            case (CarStatus.Open, CarStatus.Containment):
                EnsureAssignedOwner(car, currentUser);
                Transition(car, currentUser, request.ToStatus, request.Comment);
                return;

            case (CarStatus.Containment, CarStatus.RootCauseAnalysis):
                EnsureAssignedOwner(car, currentUser);
                ValidateRequiredText(request.ContainmentAction, 4000, "Containment action required", "Containment action is required.");
                car.ContainmentAction = request.ContainmentAction!.Trim();
                AddAudit(car, currentUser, "FieldChanged", nameof(car.ContainmentAction), null, car.ContainmentAction, null);
                Transition(car, currentUser, request.ToStatus, request.Comment);
                return;

            case (CarStatus.RootCauseAnalysis, CarStatus.CorrectiveAction):
                EnsureAssignedOwner(car, currentUser);
                ValidateRequiredText(request.RootCause, 4000, "Root cause required", "Root cause is required.");
                car.RootCause = request.RootCause!.Trim();
                AddAudit(car, currentUser, "FieldChanged", nameof(car.RootCause), null, car.RootCause, null);
                Transition(car, currentUser, request.ToStatus, request.Comment);
                return;

            case (CarStatus.CorrectiveAction, CarStatus.Verification):
                EnsureAssignedOwner(car, currentUser);
                ValidateRequiredText(request.CorrectiveActionPlan, 4000, "Corrective action plan required", "Corrective action plan is required.");
                car.CorrectiveActionPlan = request.CorrectiveActionPlan!.Trim();
                AddAudit(car, currentUser, "FieldChanged", nameof(car.CorrectiveActionPlan), null, car.CorrectiveActionPlan, null);
                Transition(car, currentUser, request.ToStatus, request.Comment);
                return;

            case (CarStatus.Verification, CarStatus.Closed):
                EnsureApprover(car, currentUser);
                ValidateRequiredText(request.VerificationNotes, 4000, "Verification notes required", "Verification notes are required to close the CAR.");
                car.VerificationNotes = request.VerificationNotes!.Trim();
                AddAudit(car, currentUser, "FieldChanged", nameof(car.VerificationNotes), null, car.VerificationNotes, null);
                Transition(car, currentUser, request.ToStatus, request.Comment);
                car.ClosedAtUtc = DateTimeOffset.UtcNow;
                return;

            case (CarStatus.Verification, CarStatus.CorrectiveAction):
                EnsureApprover(car, currentUser);
                ValidateRequiredText(request.Comment, 4000, "Comment required", "Rejecting a CAR requires a comment.");
                Transition(car, currentUser, request.ToStatus, request.Comment);
                return;
        }

        if (request.ToStatus == CarStatus.Cancelled && car.Status is not CarStatus.Closed and not CarStatus.Cancelled)
        {
            EnsureApprover(car, currentUser);
            ValidateRequiredText(request.Comment, 4000, "Comment required", "Cancelling a CAR requires a comment.");
            Transition(car, currentUser, request.ToStatus, request.Comment);
            return;
        }

        throw new HttpProblemException(StatusCodes.Status409Conflict, "Transition not allowed", $"Cannot move a CAR from {car.Status} to {request.ToStatus}.");
    }

    private void Transition(CarCase car, AppUser currentUser, CarStatus toStatus, string? comment)
    {
        var fromStatus = car.Status;
        car.Status = toStatus;
        AddAudit(car, currentUser, "Transition", nameof(car.Status), fromStatus.ToString(), toStatus.ToString(), NormalizeOptional(comment));
    }

    private void EnsureAssignedOwner(CarCase car, AppUser currentUser)
    {
        if (!_currentUserService.IsInRole(CarRoles.Owner) || car.OwnerId != currentUser.Id)
        {
            throw new HttpProblemException(StatusCodes.Status403Forbidden, "Transition denied", "Only the assigned owner can perform this transition.");
        }
    }

    private void EnsureApprover(CarCase car, AppUser currentUser)
    {
        if (!_currentUserService.IsInRole(CarRoles.Approver) || car.ApproverId != currentUser.Id)
        {
            throw new HttpProblemException(StatusCodes.Status403Forbidden, "Transition denied", "Only the assigned approver can perform this transition.");
        }
    }

    private async Task SaveChangesWithConcurrencyHandlingAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new HttpProblemException(StatusCodes.Status409Conflict, "Concurrency conflict", "This CAR has changed. Reload and try again.");
        }
    }

    private async Task<bool> TrySaveWithConcurrencyRetryAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            _dbContext.ChangeTracker.Clear();
            return false;
        }
    }

    private void AddAudit(CarCase car, AppUser user, string action, string? fieldName = null, string? oldValue = null, string? newValue = null, string? comment = null)
    {
        var auditEntry = new CarAuditHistory
        {
            CarCase = car,
            TimestampUtc = DateTimeOffset.UtcNow,
            UserId = user.Id,
            UserName = user.DisplayName,
            UserEmail = user.Email,
            Action = action,
            FieldName = fieldName,
            OldValue = oldValue,
            NewValue = newValue,
            Comment = comment
        };

        _dbContext.CarAuditHistory.Add(auditEntry);
    }

    private static CarListItemResponse ToListItem(CarCase car, DateOnly today)
    {
        return new CarListItemResponse(
            car.Id,
            car.Number,
            car.Title,
            car.Status,
            car.Severity,
            car.Plant,
            car.Owner?.DisplayName,
            car.Approver?.DisplayName,
            car.DueDate,
            car.DueDate is not null && car.DueDate < today && car.Status is not CarStatus.Closed and not CarStatus.Cancelled,
            car.RowVersion,
            car.Attachments.Count(item => !item.IsDeleted));
    }

    private static CarDetailResponse ToDetail(CarCase car)
    {
        return new CarDetailResponse(
            car.Id,
            car.Number,
            car.Title,
            car.Description,
            car.Source,
            car.Severity,
            car.Plant,
            car.Line,
            car.PartNumber,
            car.Status,
            car.DueDate,
            car.CreatedAtUtc,
            car.ClosedAtUtc,
            car.InitiatorId,
            car.Initiator.DisplayName,
            car.OwnerId,
            car.Owner?.DisplayName,
            car.ApproverId,
            car.Approver?.DisplayName,
            car.ContainmentAction,
            car.RootCause,
            car.CorrectiveActionPlan,
            car.VerificationNotes,
            car.RowVersion,
            car.Attachments
                .Where(item => !item.IsDeleted)
                .OrderByDescending(item => item.UploadedAtUtc)
                .Select(ToAttachment)
                .ToList(),
            car.AuditHistory
                .OrderByDescending(item => item.TimestampUtc)
                .Select(item => new CarAuditEntryResponse(item.Id, item.TimestampUtc, item.UserName, item.UserEmail, item.Action, item.FieldName, item.OldValue, item.NewValue, item.Comment))
                .ToList());
    }

    private static CarAttachmentResponse ToAttachment(CarAttachment attachment)
    {
        return new CarAttachmentResponse(
            attachment.Id,
            attachment.FileName,
            attachment.ContentType,
            attachment.SizeBytes,
            attachment.Sha256,
            attachment.UploadedByName,
            attachment.UploadedAtUtc,
            attachment.IsDeleted);
    }
}
