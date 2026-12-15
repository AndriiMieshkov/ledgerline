using Ledgerline.Domain.Common;
using Ledgerline.Domain.Portfolios;
using Ledgerline.Domain.Primitives;

namespace Ledgerline.Domain.Orders;

public sealed record OrderPlaced(
    OrderId OrderId, PortfolioId PortfolioId, Symbol Symbol, OrderSide Side, OrderType Type, Quantity Quantity,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record OrderAccepted(OrderId OrderId, PortfolioId PortfolioId, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record OrderFilled(
    OrderId OrderId, PortfolioId PortfolioId, Symbol Symbol, OrderSide Side, Quantity Quantity, Money Price,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record OrderCancelled(OrderId OrderId, PortfolioId PortfolioId, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record OrderRejected(OrderId OrderId, PortfolioId PortfolioId, string ReasonCode, DateTimeOffset OccurredAt)
    : IDomainEvent;
