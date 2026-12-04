using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Car.Api.Domain;
using Car.Api.Services;

namespace Car.Api.Data;

public static class DbSeeder
{
    public const string DefaultPassword = "Pass@123";

    private static readonly SeedUser[] SeedUsers =
    [
        new("initiator", "Initiator User", "initiator@acme.test", [CarRoles.Initiator]),
        new("owner", "Owner User", "owner@acme.test", [CarRoles.Owner]),
        new("approver", "Approver User", "approver@acme.test", [CarRoles.Approver]),
        new("manager", "Quality Manager", "manager@acme.test", [CarRoles.Initiator, CarRoles.Owner, CarRoles.Approver]),
        new("viewer", "Viewer User", "viewer@acme.test", []),
        new("initiator-a", "Initiator A", "initiator-a@acme.test", [CarRoles.Initiator]),
        new("initiator-b", "Initiator B", "initiator-b@acme.test", [CarRoles.Initiator]),
        new("owner-a", "Owner A", "owner-a@acme.test", [CarRoles.Owner]),
        new("owner-b", "Owner B", "owner-b@acme.test", [CarRoles.Owner]),
        new("owner-c", "Owner C", "owner-c@acme.test", [CarRoles.Owner]),
        new("approver-a", "Approver A", "approver-a@acme.test", [CarRoles.Approver]),
        new("approver-b", "Approver B", "approver-b@acme.test", [CarRoles.Approver])
    ];

    private static readonly SeedCar[] SeedCars =
    [
        new("CAR-2026-0001", "Torque check out of range", "Final audit found low torque readings on a sample assembly.", CarSource.InternalAudit, CarSeverity.High, "Acme Rockets - Plant 1", "Assembly A", "AR-1001", "initiator-a@acme.test", "owner-a@acme.test", "approver-a@acme.test", "2026-09-20", "Quarantined the affected assemblies.", "The torque tool calibration had drifted.", "Recalibrated the tool and added a weekly check.", "Three follow-up checks met the target.", CarStatus.Closed, "2026-09-01T09:00:00Z", "2026-09-17T15:00:00Z", null),
        new("CAR-2026-0002", "Duplicate inspection alert", "An inspection alert was raised twice for the same fictional batch.", CarSource.ProductionNonconformance, CarSeverity.Low, "Acme Rockets - Plant 1", "Assembly A", "AR-1002", "initiator-b@acme.test", "owner-b@acme.test", "approver-b@acme.test", "2026-09-22", null, null, null, null, CarStatus.Cancelled, "2026-09-03T10:00:00Z", null, "Duplicate of a separately tracked CAR."),
        new("CAR-2026-0003", "Paint coverage low", "Sample panels showed uneven paint coverage during inspection.", CarSource.CustomerComplaint, CarSeverity.Medium, "Acme Rockets - Plant 2", "Coating A", "AR-1003", "initiator-a@acme.test", "owner-c@acme.test", "approver-a@acme.test", "2026-09-28", "Held the affected sample panels.", "A worn spray nozzle produced an uneven pattern.", "Replaced the nozzle and added an inspection interval.", "Inspection of the next three sample lots passed.", CarStatus.Closed, "2026-09-10T08:30:00Z", "2026-10-03T14:00:00Z", null),
        new("CAR-2026-0004", "Misrouted label report", "A test label was reported as a production labeling issue.", CarSource.InternalAudit, CarSeverity.Low, "Acme Rockets - Plant 2", "Packaging A", "AR-1004", "initiator-b@acme.test", "owner-a@acme.test", "approver-b@acme.test", "2026-10-22", "Held the reported labels for review.", null, null, null, CarStatus.Cancelled, "2026-10-01T11:00:00Z", null, "Review confirmed that the report came from a simulation."),
        new("CAR-2026-0005", "Fixture alignment drift", "A fixture position shifted between routine checks.", CarSource.ProductionNonconformance, CarSeverity.High, "Acme Rockets - Plant 1", "Assembly B", "AR-1005", "initiator-a@acme.test", "owner-b@acme.test", "approver-a@acme.test", "2026-11-15", "Isolated the affected work and checked the fixture.", "A locating pin had loosened during repeated use.", "Replace the pin and add a documented inspection.", null, CarStatus.CorrectiveAction, "2026-10-12T09:15:00Z", null, null),
        new("CAR-2026-0006", "Packing label missing revision", "A fictional shipment label omitted the document revision.", CarSource.CustomerComplaint, CarSeverity.High, "Acme Rockets - Plant 2", "Packaging A", "AR-1006", "initiator-b@acme.test", "owner-c@acme.test", "approver-b@acme.test", "2026-11-25", "Held the affected cartons for relabeling.", "The print template did not include the revision field.", "Update the template and verify the release checklist.", null, CarStatus.Verification, "2026-10-20T13:00:00Z", null, null),
        new("CAR-2026-0007", "Gauge readings inconsistent", "Two checks of the same sample produced different gauge readings.", CarSource.ProductionNonconformance, CarSeverity.Medium, "Acme Rockets - Plant 1", "Inspection A", "AR-1007", "initiator-a@acme.test", "owner-a@acme.test", "approver-a@acme.test", "2026-12-03", "Set aside the gauge and used a verified replacement.", null, null, null, CarStatus.RootCauseAnalysis, "2026-10-25T08:00:00Z", null, null),
        new("CAR-2026-0008", "Material label mismatch", "A received container label did not match the sample receipt.", CarSource.Supplier, CarSeverity.Critical, "Acme Rockets - Plant 1", "Receiving A", "AR-1008", "initiator-b@acme.test", "owner-b@acme.test", "approver-b@acme.test", "2026-11-25", null, null, null, null, CarStatus.Open, "2026-10-28T10:20:00Z", null, null),
        new("CAR-2026-0009", "Seal inspection rejects", "A routine check found an increase in rejected seals.", CarSource.ProductionNonconformance, CarSeverity.High, "Acme Rockets - Plant 2", "Assembly C", "AR-1009", "initiator-a@acme.test", "owner-c@acme.test", "approver-a@acme.test", "2026-11-27", "Separated the affected samples for inspection.", null, null, null, CarStatus.Containment, "2026-11-01T09:45:00Z", null, null),
        new("CAR-2026-0010", "Carton count mismatch", "The recorded carton count differed from the sample count.", CarSource.InternalAudit, CarSeverity.Medium, "Acme Rockets - Plant 2", "Packaging B", "AR-1010", "initiator-b@acme.test", "owner-a@acme.test", "approver-b@acme.test", "2026-12-10", "Recounted and held the affected cartons.", "A manual handoff omitted the final count update.", null, null, CarStatus.CorrectiveAction, "2026-11-03T14:15:00Z", null, null),
        new("CAR-2026-0011", "Work instruction missing step", "A fictional work instruction did not include a final inspection step.", CarSource.InternalAudit, CarSeverity.Medium, "Acme Rockets - Plant 1", "Assembly A", "AR-1011", "initiator-a@acme.test", "owner-b@acme.test", "approver-a@acme.test", "2026-12-15", "Added a temporary check for the affected work.", "The document update did not include the final review change.", null, null, CarStatus.RootCauseAnalysis, "2026-11-05T11:30:00Z", null, null),
        new("CAR-2026-0012", "Weld sample inspection failure", "A sample weld did not pass the documented visual check.", CarSource.ProductionNonconformance, CarSeverity.Critical, "Acme Rockets - Plant 1", "Fabrication A", "AR-1012", "initiator-b@acme.test", "owner-c@acme.test", "approver-b@acme.test", "2026-12-18", "Held the affected samples for review.", "The setup checklist did not reflect the current setting.", "Updated the checklist and retrained the sample team.", null, CarStatus.Verification, "2026-11-07T08:40:00Z", null, null),
        new("CAR-2026-0013", "Fastener bin mixed", "A sample bin contained two different fastener sizes.", CarSource.ProductionNonconformance, CarSeverity.Medium, "Acme Rockets - Plant 2", "Assembly C", "AR-1013", "initiator-a@acme.test", "owner-a@acme.test", "approver-a@acme.test", "2026-12-12", null, null, null, null, CarStatus.Containment, "2026-11-10T09:10:00Z", null, null),
        new("CAR-2026-0014", "Barcode unreadable", "A printed barcode could not be read during a sample scan.", CarSource.CustomerComplaint, CarSeverity.Medium, "Acme Rockets - Plant 2", "Packaging B", "AR-1014", "initiator-b@acme.test", "owner-b@acme.test", "approver-b@acme.test", "2026-12-01", null, null, null, null, CarStatus.Open, "2026-11-14T12:00:00Z", null, null),
        new("CAR-2026-0015", "Tooling sensor false alarm", "A fixture sensor raised repeated false alarms in a test run.", CarSource.ProductionNonconformance, CarSeverity.Low, "Acme Rockets - Plant 1", "Fabrication B", "AR-1015", "initiator-a@acme.test", "owner-c@acme.test", "approver-a@acme.test", "2026-12-20", "Paused the affected test run and checked the fixture.", "A connector was not seated securely.", "Add a connector check to the setup instructions.", null, CarStatus.CorrectiveAction, "2026-11-16T10:00:00Z", null, null),
        new("CAR-2026-0016", "Surface blemishes during coating", "Sample parts showed visible blemishes after coating.", CarSource.ProductionNonconformance, CarSeverity.High, "Acme Rockets - Plant 2", "Coating A", "AR-1016", "initiator-b@acme.test", "owner-a@acme.test", "approver-b@acme.test", "2026-12-23", "Separated the affected sample parts.", null, null, null, CarStatus.RootCauseAnalysis, "2026-11-18T15:25:00Z", null, null),
        new("CAR-2026-0017", "Incorrect carton divider", "A sample carton used a divider of the wrong size.", CarSource.Supplier, CarSeverity.Low, "Acme Rockets - Plant 2", "Packaging A", "AR-1017", "initiator-a@acme.test", "owner-b@acme.test", "approver-a@acme.test", "2026-12-24", "Held the remaining dividers for inspection.", null, null, null, CarStatus.Containment, "2026-11-20T08:50:00Z", null, null),
        new("CAR-2026-0018", "Training checklist incomplete", "A sample training checklist was missing a review signature.", CarSource.InternalAudit, CarSeverity.Low, "Acme Rockets - Plant 1", "Training A", "AR-1018", "initiator-b@acme.test", "owner-c@acme.test", "approver-b@acme.test", "2026-12-09", null, null, null, null, CarStatus.Open, "2026-11-22T13:30:00Z", null, null),
        new("CAR-2026-0019", "Dimension check sheet missing", "A fictional sample lot did not include its dimension check sheet.", CarSource.InternalAudit, CarSeverity.Medium, "Acme Rockets - Plant 1", "Inspection A", null, "initiator-a@acme.test", null, null, null, null, null, null, null, CarStatus.Draft, "2026-11-25T09:00:00Z", null, null),
        new("CAR-2026-0020", "Batch tag print shifted", "A sample batch tag printed outside its expected label area.", CarSource.ProductionNonconformance, CarSeverity.Medium, "Acme Rockets - Plant 2", "Packaging B", "AR-1020", "initiator-b@acme.test", "owner-a@acme.test", "approver-b@acme.test", "2026-12-31", null, null, null, null, CarStatus.Draft, "2026-11-26T14:20:00Z", null, null)
    ];

    public static async Task SeedAsync(CarDbContext dbContext, PasswordService passwordService)
    {
        await dbContext.Database.EnsureCreatedAsync();

        await SeedUsersAsync(dbContext, passwordService);
        await SeedCarsAsync(dbContext);
        await EnsureSequenceAsync(dbContext);
    }

    private static async Task SeedUsersAsync(CarDbContext dbContext, PasswordService passwordService)
    {
        var existingUsers = await dbContext.Users
            .AsNoTracking()
            .Select(user => new { user.Username, user.Email })
            .ToListAsync();

        var existingUsernames = existingUsers
            .Select(user => user.Username)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existingEmails = existingUsers
            .Select(user => user.Email)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var usersToAdd = SeedUsers
            .Where(user => !existingUsernames.Contains(user.Username) && !existingEmails.Contains(user.Email))
            .Select(user => CreateUser(passwordService, user.Username, user.DisplayName, user.Email, user.Roles))
            .ToArray();

        if (usersToAdd.Length == 0)
        {
            return;
        }

        dbContext.Users.AddRange(usersToAdd);
        await dbContext.SaveChangesAsync();
    }

    private static async Task SeedCarsAsync(CarDbContext dbContext)
    {
        var existingNumbers = (await dbContext.Cars
                .AsNoTracking()
                .Select(car => car.Number)
                .ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var usersByEmail = (await dbContext.Users
                .AsNoTracking()
                .ToListAsync())
            .ToDictionary(user => user.Email, StringComparer.OrdinalIgnoreCase);

        var carsToAdd = new List<CarCase>();
        var auditsToAdd = new List<CarAuditHistory>();

        foreach (var seedCar in SeedCars)
        {
            if (existingNumbers.Contains(seedCar.Number))
            {
                continue;
            }

            var initiator = ResolveSeedUser(usersByEmail, seedCar.InitiatorEmail, nameof(seedCar.InitiatorEmail));
            var owner = ResolveOptionalSeedUser(usersByEmail, seedCar.OwnerEmail, nameof(seedCar.OwnerEmail));
            var approver = ResolveOptionalSeedUser(usersByEmail, seedCar.ApproverEmail, nameof(seedCar.ApproverEmail));
            var createdAtUtc = DateTimeOffset.Parse(seedCar.CreatedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
            var closedAtUtc = string.IsNullOrWhiteSpace(seedCar.ClosedAtUtc)
                ? (DateTimeOffset?)null
                : DateTimeOffset.Parse(seedCar.ClosedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);

            var car = new CarCase
            {
                Number = seedCar.Number,
                Title = seedCar.Title,
                Description = seedCar.Description,
                Source = seedCar.Source,
                Severity = seedCar.Severity,
                Plant = seedCar.Plant,
                Line = seedCar.Line,
                PartNumber = seedCar.PartNumber,
                InitiatorId = initiator.Id,
                OwnerId = owner?.Id,
                ApproverId = approver?.Id,
                DueDate = ParseDateOnly(seedCar.DueDate),
                ContainmentAction = seedCar.ContainmentAction,
                RootCause = seedCar.RootCause,
                CorrectiveActionPlan = seedCar.CorrectiveActionPlan,
                VerificationNotes = seedCar.VerificationNotes,
                Status = seedCar.Status,
                CreatedAtUtc = createdAtUtc,
                ClosedAtUtc = closedAtUtc
            };

            carsToAdd.Add(car);
            auditsToAdd.AddRange(CreateAuditEntries(car, initiator, owner, approver, seedCar, createdAtUtc, closedAtUtc));
            existingNumbers.Add(seedCar.Number);
        }

        if (carsToAdd.Count == 0)
        {
            return;
        }

        dbContext.Cars.AddRange(carsToAdd);
        dbContext.CarAuditHistory.AddRange(auditsToAdd);
        await dbContext.SaveChangesAsync();
    }

    private static async Task EnsureSequenceAsync(CarDbContext dbContext)
    {
        var sequence = await dbContext.CarSequences.SingleOrDefaultAsync(item => item.Id == 1);
        if (sequence is null)
        {
            sequence = new CarSequence { Id = 1, NextNumber = 1 };
            dbContext.CarSequences.Add(sequence);
        }

        var maxNumber = 0;
        foreach (var number in await dbContext.Cars.AsNoTracking().Select(car => car.Number).ToListAsync())
        {
            if (TryGetSequenceNumber(number, out var parsedNumber) && parsedNumber > maxNumber)
            {
                maxNumber = parsedNumber;
            }
        }

        var nextNumber = Math.Max(1, maxNumber + 1);
        if (sequence.NextNumber != nextNumber)
        {
            sequence.NextNumber = nextNumber;
            await dbContext.SaveChangesAsync();
        }
    }

    private static AppUser CreateUser(PasswordService passwordService, string username, string displayName, string email, string[] roles)
    {
        var user = new AppUser
        {
            Username = username,
            DisplayName = displayName,
            Email = email,
            PasswordHash = string.Empty
        };

        user.PasswordHash = passwordService.HashPassword(user, DefaultPassword);
        user.Roles = roles.Select(role => new UserRole
        {
            User = user,
            RoleName = role
        }).ToList();

        return user;
    }

    private static IEnumerable<CarAuditHistory> CreateAuditEntries(
        CarCase car,
        AppUser initiator,
        AppUser? owner,
        AppUser? approver,
        SeedCar seedCar,
        DateTimeOffset createdAtUtc,
        DateTimeOffset? closedAtUtc)
    {
        var entries = new List<CarAuditHistory>
        {
            CreateAuditEntry(car, initiator, "Created", createdAtUtc, comment: "Seed data imported.")
        };

        var nextTimestamp = createdAtUtc.AddMinutes(1);

        if (!string.IsNullOrWhiteSpace(seedCar.ContainmentAction))
        {
            entries.Add(CreateAuditEntry(car, owner ?? initiator, "FieldChanged", nextTimestamp, nameof(car.ContainmentAction), null, seedCar.ContainmentAction));
            nextTimestamp = nextTimestamp.AddMinutes(1);
        }

        if (!string.IsNullOrWhiteSpace(seedCar.RootCause))
        {
            entries.Add(CreateAuditEntry(car, owner ?? initiator, "FieldChanged", nextTimestamp, nameof(car.RootCause), null, seedCar.RootCause));
            nextTimestamp = nextTimestamp.AddMinutes(1);
        }

        if (!string.IsNullOrWhiteSpace(seedCar.CorrectiveActionPlan))
        {
            entries.Add(CreateAuditEntry(car, owner ?? initiator, "FieldChanged", nextTimestamp, nameof(car.CorrectiveActionPlan), null, seedCar.CorrectiveActionPlan));
            nextTimestamp = nextTimestamp.AddMinutes(1);
        }

        if (!string.IsNullOrWhiteSpace(seedCar.VerificationNotes))
        {
            entries.Add(CreateAuditEntry(car, approver ?? owner ?? initiator, "FieldChanged", nextTimestamp, nameof(car.VerificationNotes), null, seedCar.VerificationNotes));
            nextTimestamp = nextTimestamp.AddMinutes(1);
        }

        if (seedCar.Status != CarStatus.Draft)
        {
            var transitionUser = seedCar.Status switch
            {
                CarStatus.Closed => approver ?? owner ?? initiator,
                CarStatus.Cancelled => approver ?? initiator,
                CarStatus.Open => initiator,
                _ => owner ?? initiator
            };

            var transitionTimestamp = closedAtUtc ?? nextTimestamp;
            entries.Add(CreateAuditEntry(
                car,
                transitionUser,
                "Transition",
                transitionTimestamp,
                newValue: seedCar.Status.ToString(),
                comment: seedCar.CancellationComment ?? $"Seed data loaded in {seedCar.Status} status."));
        }

        return entries;
    }

    private static CarAuditHistory CreateAuditEntry(
        CarCase car,
        AppUser user,
        string action,
        DateTimeOffset timestampUtc,
        string? fieldName = null,
        string? oldValue = null,
        string? newValue = null,
        string? comment = null)
    {
        return new CarAuditHistory
        {
            CarCase = car,
            TimestampUtc = timestampUtc,
            UserId = user.Id,
            UserName = user.DisplayName,
            UserEmail = user.Email,
            Action = action,
            FieldName = fieldName,
            OldValue = oldValue,
            NewValue = newValue,
            Comment = comment
        };
    }

    private static AppUser ResolveSeedUser(IReadOnlyDictionary<string, AppUser> usersByEmail, string email, string columnName)
    {
        return ResolveOptionalSeedUser(usersByEmail, email, columnName)
            ?? throw new InvalidOperationException($"Seed user '{email}' referenced by '{columnName}' was not found.");
    }

    private static AppUser? ResolveOptionalSeedUser(IReadOnlyDictionary<string, AppUser> usersByEmail, string? email, string columnName)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        if (usersByEmail.TryGetValue(email, out var user))
        {
            return user;
        }

        throw new InvalidOperationException($"Seed user '{email}' referenced by '{columnName}' was not found.");
    }

    private static DateOnly? ParseDateOnly(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : DateOnly.Parse(value, CultureInfo.InvariantCulture);
    }

    private static bool TryGetSequenceNumber(string carNumber, out int sequenceNumber)
    {
        sequenceNumber = 0;
        var lastDashIndex = carNumber.LastIndexOf('-');
        if (lastDashIndex < 0 || lastDashIndex == carNumber.Length - 1)
        {
            return false;
        }

        return int.TryParse(carNumber[(lastDashIndex + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out sequenceNumber);
    }

    private sealed record SeedUser(string Username, string DisplayName, string Email, string[] Roles);

    private sealed record SeedCar(
        string Number,
        string Title,
        string Description,
        CarSource Source,
        CarSeverity Severity,
        string Plant,
        string? Line,
        string? PartNumber,
        string InitiatorEmail,
        string? OwnerEmail,
        string? ApproverEmail,
        string? DueDate,
        string? ContainmentAction,
        string? RootCause,
        string? CorrectiveActionPlan,
        string? VerificationNotes,
        CarStatus Status,
        string CreatedAtUtc,
        string? ClosedAtUtc,
        string? CancellationComment);
}
