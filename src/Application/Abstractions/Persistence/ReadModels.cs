using Ledgerline.Application.Common;
using Ledgerline.Domain.Orders;

namespace Ledgerline.Application.Abstractions.Persistence;

/// <summary>
/// Read side (CQRS-lite): untracked queries that return DTOs directly. <c>ownerId</c> restricts the
/// result to one owner's portfolios; <c>null</c> means no restriction (admins).
/// </summary>
public interface IPortfolioQueries
{
    Task<PortfolioDto?> GetAsync(Guid portfolioId, string? ownerId, CancellationToken cancellationToken);

    Task<IReadOnlyList<PortfolioDto>> ListAsync(string? ownerId, CancellationToken cancellationToken);

    /// <summary>
    /// Stored values since <paramref name="from"/>, oldest first, thinned to the last one of every
    /// <paramref name="stepMinutes"/>. Returns <c>null</c> when the portfolio does not exist or is not visible.
    /// </summary>
    Task<IReadOnlyList<ValuePointDto>?> ListValuesAsync(
        Guid portfolioId, string? ownerId, DateTimeOffset from, int stepMinutes, CancellationToken cancellationToken);
}

public interface IOrderQueries
{
    Task<OrderDto?> GetAsync(Guid orderId, string? ownerId, CancellationToken cancellationToken);

    /// <summary>Returns <c>null</c> when the portfolio does not exist or is not visible; newest orders first.</summary>
    Task<PagedList<OrderDto>?> ListAsync(
        Guid portfolioId, string? ownerId, OrderStatus? status, int page, int pageSize, CancellationToken cancellationToken);

    /// <summary>Open limit orders, of every owner, that the current reference prices reach; oldest first. System use only.</summary>
    Task<IReadOnlyList<Guid>> ListMarketableAsync(CancellationToken cancellationToken);
}

public interface IPriceAlertQueries
{
    /// <summary>One owner's alerts, newest first. There is no unrestricted form: alerts are private, also from admins.</summary>
    Task<IReadOnlyList<PriceAlertDto>> ListAsync(string ownerId, CancellationToken cancellationToken);
}

public interface IInstrumentQueries
{
    /// <summary>Every tradable instrument, ordered by symbol.</summary>
    Task<IReadOnlyList<InstrumentDto>> ListAsync(CancellationToken cancellationToken);
}
