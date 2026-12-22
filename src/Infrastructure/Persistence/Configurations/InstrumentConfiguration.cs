using Ledgerline.Domain.Common;
using Ledgerline.Domain.Instruments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ledgerline.Infrastructure.Persistence.Configurations;

internal sealed class InstrumentConfiguration : IEntityTypeConfiguration<Instrument>
{
    internal const string ReferencePriceField = "_referencePrice";

    public void Configure(EntityTypeBuilder<Instrument> builder)
    {
        builder.ToTable("Instruments");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).HasColumnName("Symbol").ValueGeneratedNever();
        builder.Property(i => i.Name).HasMaxLength(Instrument.MaxNameLength);
        builder.Property(i => i.Currency);
        builder.Property<decimal>(ReferencePriceField).HasColumnName("ReferencePrice");

        builder.Ignore(i => i.Symbol);
        builder.Ignore(i => i.ReferencePrice);

        builder.HasData(Seed());
    }

    /// <summary>Reference data for development and demos. Prices are illustrative, not market data.</summary>
    private static IEnumerable<object> Seed() =>
    [
        Row("AAPL", "Apple Inc.", 230.00m),
        Row("MSFT", "Microsoft Corp.", 420.00m),
        Row("NVDA", "NVIDIA Corp.", 135.00m),
        Row("AMZN", "Amazon.com Inc.", 210.00m),
        Row("GOOGL", "Alphabet Inc. Class A", 175.00m),
        Row("META", "Meta Platforms Inc.", 580.00m),
        Row("JPM", "JPMorgan Chase & Co.", 240.00m),
        Row("BRK.B", "Berkshire Hathaway Inc. Class B", 470.00m),
    ];

    // Anonymous type: HasData matches members by name, including the private price field.
    private static object Row(string symbol, string name, decimal price) =>
        new { Id = Symbol.Of(symbol), Name = name, Currency = Currency.Usd, _referencePrice = price };
}
