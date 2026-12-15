using Ledgerline.Domain.Instruments;
using Ledgerline.Domain.Orders;
using Ledgerline.Domain.Portfolios;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ledgerline.Infrastructure.Persistence.Configurations;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    private const int EnumLength = 16;

    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders", t => t.HasCheckConstraint("CK_Orders_Quantity", "[Quantity] > 0"));
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).ValueGeneratedNever();

        builder.HasOne<Portfolio>().WithMany().HasForeignKey(o => o.PortfolioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Instrument>().WithMany().HasForeignKey(o => o.Symbol).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(o => new { o.PortfolioId, o.CreatedAt });

        builder.Property(o => o.Side).HasConversion<string>().HasMaxLength(EnumLength).IsUnicode(false);
        builder.Property(o => o.Type).HasConversion<string>().HasMaxLength(EnumLength).IsUnicode(false);
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(EnumLength).IsUnicode(false);
        builder.Property(o => o.Quantity);
        builder.Property(o => o.RejectionCode).HasMaxLength(Order.MaxRejectionCodeLength).IsUnicode(false);

        builder.ComplexProperty(o => o.ReservedAmount, m => MoneyMapping.Columns(m, "ReservedAmount"));
        builder.ComplexProperty(o => o.LimitPrice, m => MoneyMapping.Columns(m, "LimitPrice"));
        builder.ComplexProperty(o => o.FillPrice, m => MoneyMapping.Columns(m, "FillPrice"));

        builder.Property<byte[]>(ShadowProperties.RowVersion).IsRowVersion();

        builder.Ignore(o => o.IsOpen);
        builder.Ignore(o => o.DomainEvents);
    }
}
