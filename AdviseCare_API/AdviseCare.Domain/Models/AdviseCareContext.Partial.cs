using Microsoft.EntityFrameworkCore;

namespace AdviseCare.Domain.Models;

// Hand-written additions to the scaffolded AdviseCareContext. Kept in its own file so re-scaffolding
// with EF Core Power Tools does not overwrite them.
public partial class AdviseCareContext
{
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        // isEnabled has DEFAULT 1 in the database. Without this, EF skips "false" on insert (it is the CLR default)
        // and the database would store "true", so a new preference row could never start turned off.
        modelBuilder.Entity<Notificationpreference>()
            .Property(e => e.IsEnabled)
            .ValueGeneratedNever();

        modelBuilder.Entity<Casemessage>()
            .Property(e => e.Origin)
            .IsRequired()
            .HasMaxLength(30)
            .HasDefaultValue("human")
            .HasColumnName("origin");

        modelBuilder.Entity<Account>()
            .Property(e => e.IsSystem)
            .IsRequired()
            .HasDefaultValue(false)
            .HasColumnName("isSystem");

        modelBuilder.Entity<Supportcategory>()
            .Property(e => e.IsAiEligible)
            .IsRequired()
            .HasDefaultValue(false)
            .HasColumnName("isAiEligible");

        modelBuilder.Entity<Case>()
            .Property(e => e.AiReturnedAt)
            .HasPrecision(3)
            .HasColumnName("aiReturnedAt");

        modelBuilder.Entity<AiRequest>(entity =>
        {
            entity.ToTable("AIREQUESTS");
            entity.HasKey(e => e.AiRequestId);
            entity.Property(e => e.AiRequestId)
                .HasDefaultValueSql("(newsequentialid())")
                .HasColumnName("aiRequestId");
            entity.Property(e => e.CaseId).HasColumnName("caseId");
            entity.Property(e => e.CaseMessageId).HasColumnName("caseMessageId");
            entity.Property(e => e.RequestedBy).HasColumnName("requestedBy");
            entity.Property(e => e.ErrorMessage)
                .HasMaxLength(2000)
                .HasColumnName("errorMessage");
            entity.Property(e => e.Model)
                .IsRequired()
                .HasMaxLength(100)
                .HasColumnName("model");
            entity.Property(e => e.CreatedAt)
                .HasPrecision(3)
                .HasDefaultValueSql("(sysutcdatetime())")
                .HasColumnName("createdAt");
            entity.Property(e => e.InputTokenCount).HasColumnName("inputTokenCount");
            entity.Property(e => e.OutputTokenCount).HasColumnName("outputTokenCount");
            entity.Property(e => e.Purpose)
                .IsRequired()
                .HasMaxLength(30)
                .HasColumnName("purpose");
            entity.Property(e => e.Status)
                .IsRequired()
                .HasMaxLength(30)
                .HasColumnName("status");
            entity.HasIndex(e => new { e.CreatedAt, e.Status }, "IX_AIREQUESTS_createdAt_status");
            entity.HasIndex(e => new { e.CaseId, e.CreatedAt }, "IX_AIREQUESTS_caseId_createdAt");
            entity.HasOne(e => e.CaseMessage)
                .WithMany()
                .HasForeignKey(e => e.CaseMessageId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_AIREQUESTS_caseMessageId");
        });
    }
}
