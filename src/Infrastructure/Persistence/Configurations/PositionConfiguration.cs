using Ledgerline.Domain.Portfolios;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ledgerline.Infrastructure.Persistence.Configurations;

internal sealed class PositionConfiguration : IEntityTypeConfiguration<Position>
{
    public void Configure(EntityTypeBuilder<Position> builder)
    {
        builder.ToTable("Positions", t =>
        {
            t.HasCheckConstraint("CK_Positions_Quantity", "[Quantity] > 0");
            t.HasCheckConstraint("CK_Positions_ReservedQuantity", "[ReservedQuantity] >= 0 AND [ReservedQuantity] <= [Quantity]");
        });

        builder.Property<PortfolioId>(ShadowProperties.PortfolioId);
        builder.HasKey(ShadowProperties.PortfolioId, nameof(Position.Id));
        builder.Property(p => p.Id).HasColumnName("Symbol").ValueGeneratedNever();

        builder.Property(p => p.Quantity);
        builder.Property(p => p.ReservedQuantity);
        builder.ComplexProperty(p => p.AverageCost, m => MoneyMapping.Columns(m, "AverageCost"));

        // A sell reserves shares without touching the portfolio row, so positions carry their own token.
        builder.Property<byte[]>(ShadowProperties.RowVersion).IsRowVersion();

        builder.Ignore(p => p.Symbol);
        builder.Ignore(p => p.AvailableQuantity);
    }
}
