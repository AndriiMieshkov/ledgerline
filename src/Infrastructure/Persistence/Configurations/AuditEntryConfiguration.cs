using Ledgerline.Domain.Auditing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ledgerline.Infrastructure.Persistence.Configurations;

internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("AuditEntries");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        // Get-only properties: mapped explicitly, written once through the constructor.
        builder.Property(a => a.OccurredAt);
        builder.Property(a => a.Actor).HasMaxLength(AuditEntry.MaxActorLength);
        builder.Property(a => a.Action).HasMaxLength(AuditEntry.MaxActionLength).IsUnicode(false);
        builder.Property(a => a.EntityType).HasMaxLength(AuditEntry.MaxEntityTypeLength).IsUnicode(false);
        builder.Property(a => a.EntityId).HasMaxLength(AuditEntry.MaxEntityIdLength).IsUnicode(false);
        builder.Property(a => a.CorrelationId).HasMaxLength(AuditEntry.MaxCorrelationIdLength).IsUnicode(false);
        builder.Property(a => a.Details).HasMaxLength(AuditEntry.MaxDetailsLength);

        builder.HasIndex(a => new { a.EntityType, a.EntityId });
        builder.HasIndex(a => a.OccurredAt);
        builder.HasIndex(a => a.CorrelationId);
    }
}
