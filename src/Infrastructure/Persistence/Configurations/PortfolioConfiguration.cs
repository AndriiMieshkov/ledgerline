using Ledgerline.Domain.Portfolios;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ledgerline.Infrastructure.Persistence.Configurations;

internal sealed class PortfolioConfiguration : IEntityTypeConfiguration<Portfolio>
{
    public void Configure(EntityTypeBuilder<Portfolio> builder)
    {
        // Last line of defence for the cash invariants the aggregate already enforces.
        builder.ToTable("Portfolios", t =>
        {
            t.HasCheckConstraint("CK_Portfolios_Cash", "[CashAmount] >= 0");
            t.HasCheckConstraint("CK_Portfolios_ReservedCash", "[ReservedCashAmount] >= 0 AND [ReservedCashAmount] <= [CashAmount]");
        });
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.OwnerId).HasMaxLength(Portfolio.MaxOwnerIdLength);
        builder.HasIndex(p => p.OwnerId);
        builder.Property(p => p.Name).HasMaxLength(Portfolio.MaxNameLength);

        builder.ComplexProperty(p => p.Cash, m => MoneyMapping.Columns(m, "Cash"));
        builder.ComplexProperty(p => p.ReservedCash, m => MoneyMapping.Columns(m, "ReservedCash"));
        builder.ComplexProperty(p => p.MaxPositionValue, m => MoneyMapping.Columns(m, "MaxPositionValue"));

        builder.Property<byte[]>(ShadowProperties.RowVersion).IsRowVersion();

        // Positions belong to the aggregate: always loaded with it, deleted with it.
        builder.HasMany(p => p.Positions)
            .WithOne()
            .HasForeignKey(ShadowProperties.PortfolioId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Positions)
            .HasField("_positions")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .AutoInclude();

        builder.Ignore(p => p.AvailableCash);
        builder.Ignore(p => p.Currency);
        builder.Ignore(p => p.DomainEvents);
    }
}
