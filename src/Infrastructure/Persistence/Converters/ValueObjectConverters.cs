using Ledgerline.Domain.Alerts;
using Ledgerline.Domain.Common;
using Ledgerline.Domain.Orders;
using Ledgerline.Domain.Portfolios;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Ledgerline.Infrastructure.Persistence.Converters;

// Single-value objects map to one column. Reading back goes through the same factory as the
// domain, so a corrupted row fails loudly instead of creating an invalid object.

internal sealed class SymbolConverter() : ValueConverter<Symbol, string>(v => v.Value, v => Symbol.Of(v));

internal sealed class CurrencyConverter() : ValueConverter<Currency, string>(v => v.Code, v => Currency.Of(v));

internal sealed class QuantityConverter() : ValueConverter<Quantity, int>(v => v.Value, v => Quantity.Of(v));

internal sealed class OrderIdConverter() : ValueConverter<OrderId, Guid>(v => v.Value, v => new OrderId(v));

internal sealed class PortfolioIdConverter() : ValueConverter<PortfolioId, Guid>(v => v.Value, v => new PortfolioId(v));

internal sealed class PriceAlertIdConverter() : ValueConverter<PriceAlertId, Guid>(v => v.Value, v => new PriceAlertId(v));
