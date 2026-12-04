using Microsoft.EntityFrameworkCore;
using Car.Api.Domain;

namespace Car.Api.Data;

public sealed class CarDbContext : DbContext
{
    public CarDbContext(DbContextOptions<CarDbContext> options)
        : base(options)
    {
    }

    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<CarSequence> CarSequences => Set<CarSequence>();
    public DbSet<CarCase> Cars => Set<CarCase>();
    public DbSet<CarAttachment> CarAttachments => Set<CarAttachment>();
    public DbSet<CarAuditHistory> CarAuditHistory => Set<CarAuditHistory>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.HasIndex(user => user.Username).IsUnique();
            entity.HasIndex(user => user.Email).IsUnique();
            entity.Property(user => user.Username).HasMaxLength(100);
            entity.Property(user => user.DisplayName).HasMaxLength(200);
            entity.Property(user => user.Email).HasMaxLength(200);
            entity.Property(user => user.PasswordHash).HasMaxLength(1000);
        });

        modelBuilder.Entity<UserRole>(entity =>
        {
            entity.HasIndex(role => new { role.UserId, role.RoleName }).IsUnique();
            entity.Property(role => role.RoleName).HasMaxLength(100);
        });

        modelBuilder.Entity<CarSequence>(entity =>
        {
            entity.HasData(new CarSequence { Id = 1, NextNumber = 1 });
        });

        modelBuilder.Entity<CarCase>(entity =>
        {
            entity.HasIndex(car => car.Number).IsUnique();
            entity.Property(car => car.Number).HasMaxLength(32);
            entity.Property(car => car.Title).HasMaxLength(200);
            entity.Property(car => car.Description).HasMaxLength(4000);
            entity.Property(car => car.Plant).HasMaxLength(200);
            entity.Property(car => car.Line).HasMaxLength(200);
            entity.Property(car => car.PartNumber).HasMaxLength(100);
            entity.Property(car => car.Status).HasConversion<string>().HasMaxLength(64);
            entity.Property(car => car.Source).HasConversion<string>().HasMaxLength(64);
            entity.Property(car => car.Severity).HasConversion<string>().HasMaxLength(64);
            entity.Property(car => car.RowVersion).HasMaxLength(64).IsConcurrencyToken();
            entity.HasOne(car => car.Initiator).WithMany().HasForeignKey(car => car.InitiatorId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(car => car.Owner).WithMany().HasForeignKey(car => car.OwnerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(car => car.Approver).WithMany().HasForeignKey(car => car.ApproverId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CarAttachment>(entity =>
        {
            entity.Property(attachment => attachment.FileName).HasMaxLength(260);
            entity.Property(attachment => attachment.ContentType).HasMaxLength(200);
            entity.Property(attachment => attachment.Sha256).HasMaxLength(128);
            entity.Property(attachment => attachment.UploadedByName).HasMaxLength(200);
        });

        modelBuilder.Entity<CarAuditHistory>(entity =>
        {
            entity.Property(audit => audit.UserName).HasMaxLength(200);
            entity.Property(audit => audit.UserEmail).HasMaxLength(200);
            entity.Property(audit => audit.Action).HasMaxLength(100);
            entity.Property(audit => audit.FieldName).HasMaxLength(100);
        });
    }
}
