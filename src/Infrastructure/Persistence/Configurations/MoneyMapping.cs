using Ledgerline.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ledgerline.Infrastructure.Persistence.Configurations;

internal static class MoneyMapping
{
    /// <summary>Maps <see cref="Money"/> as a complex type: two columns, <c>{name}Amount</c> and <c>{name}Currency</c>.</summary>
    public static void Columns(ComplexPropertyBuilder<Money> money, string name)
    {
        money.Property(m => m.Amount).HasColumnName($"{name}Amount");
        money.Property(m => m.Currency).HasColumnName($"{name}Currency");
        money.Ignore(m => m.IsZero);
        money.Ignore(m => m.IsPositive);
        money.Ignore(m => m.IsNegative);
    }
}
