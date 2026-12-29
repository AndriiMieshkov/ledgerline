using Ledgerline.Domain.Portfolios;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ledgerline.Infrastructure.Persistence.Configurations;

internal sealed class ValueSnapshotConfiguration : IEntityTypeConfiguration<ValueSnapshot>
{
    public void Configure(EntityTypeBuilder<ValueSnapshot> builder)
    {
        builder.ToTable("ValueSnapshots");

        // Clustered in chart order: a range of one portfolio is one short scan.
        builder.HasKey(s => new { s.PortfolioId, s.TakenAt });
        // Whole minutes need no fractions of a second.
        builder.Property(s => s.TakenAt).HasPrecision(0);
        // The recorder checks the newest minute and deletes the oldest ones, across portfolios.
        builder.HasIndex(s => s.TakenAt);

        builder.HasOne<Portfolio>().WithMany().HasForeignKey(s => s.PortfolioId).OnDelete(DeleteBehavior.Cascade);
        builder.ComplexProperty(s => s.Value, m => MoneyMapping.Columns(m, "Value"));
    }
}
