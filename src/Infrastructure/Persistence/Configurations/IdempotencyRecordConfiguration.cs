using Ledgerline.Infrastructure.Persistence.Idempotency;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ledgerline.Infrastructure.Persistence.Configurations;

internal sealed class IdempotencyRecordConfiguration : IEntityTypeConfiguration<IdempotencyRecordEntity>
{
    public void Configure(EntityTypeBuilder<IdempotencyRecordEntity> builder)
    {
        builder.ToTable("IdempotencyRecords");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).HasMaxLength(32).IsFixedLength().ValueGeneratedNever();
        builder.Property(r => r.Scope).HasMaxLength(500);
        builder.Property(r => r.Key).HasMaxLength(100).IsUnicode(false);
        builder.Property(r => r.RequestHash).HasMaxLength(64).IsFixedLength().IsUnicode(false);
        builder.HasIndex(r => r.CreatedAt);
    }
}
