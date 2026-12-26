using Ledgerline.Domain.Alerts;
using Ledgerline.Domain.Instruments;
using Ledgerline.Domain.Portfolios;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ledgerline.Infrastructure.Persistence.Configurations;

/// <summary>
/// No row version: an alert changes once, by the one price simulator, and deleting it must succeed
/// even if it has just triggered.
/// </summary>
internal sealed class PriceAlertConfiguration : IEntityTypeConfiguration<PriceAlert>
{
    private const int EnumLength = 16;

    public void Configure(EntityTypeBuilder<PriceAlert> builder)
    {
        builder.ToTable("PriceAlerts", t =>
        {
            t.HasCheckConstraint("CK_PriceAlerts_TargetPrice", "[TargetPriceAmount] > 0");
            t.HasCheckConstraint(
                "CK_PriceAlerts_Triggered",
                "([TriggeredAt] IS NULL AND [TriggeredPriceAmount] IS NULL) OR ([TriggeredAt] IS NOT NULL AND [TriggeredPriceAmount] IS NOT NULL)");
        });
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.OwnerId).HasMaxLength(Portfolio.MaxOwnerIdLength);
        builder.HasIndex(a => a.OwnerId);
        builder.HasOne<Instrument>().WithMany().HasForeignKey(a => a.Symbol).OnDelete(DeleteBehavior.Restrict);
        // Every tick looks for active alerts by symbol; triggered ones only pile up.
        builder.HasIndex(a => a.Symbol).HasFilter("[TriggeredAt] IS NULL");

        builder.Property(a => a.Direction).HasConversion<string>().HasMaxLength(EnumLength).IsUnicode(false);
        builder.ComplexProperty(a => a.TargetPrice, m => MoneyMapping.Columns(m, "TargetPrice"));
        builder.ComplexProperty(a => a.TriggeredPrice, m => MoneyMapping.Columns(m, "TriggeredPrice"));

        builder.Ignore(a => a.IsActive);
        builder.Ignore(a => a.DomainEvents);
    }
}
