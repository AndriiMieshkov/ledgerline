using System.Text.Json.Serialization;
using FluentValidation;
using Ledgerline.Application.Abstractions;
using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Application.Common;
using Ledgerline.Domain.Common;
using Ledgerline.Domain.Orders;
using Ledgerline.Domain.Portfolios;

namespace Ledgerline.Application.Orders;

/// <summary>Command pattern: the request as a record that can be validated, audited, hashed and replayed.</summary>
public sealed record PlaceOrderCommand(
    Guid PortfolioId,
    string Symbol,
    OrderSide Side,
    OrderType Type,
    int Quantity,
    decimal? LimitPrice,
    [property: JsonIgnore] string IdempotencyKey) : ICommand<OrderDto>, IIdempotentCommand, IAuditedCommand
{
    [JsonIgnore]
    public string IdempotencyScope => "orders.place";

    [JsonIgnore]
    public string AuditEntityType => "Portfolio";

    [JsonIgnore]
    public string AuditEntityId => PortfolioId.ToString();
}

internal sealed class PlaceOrderValidator : AbstractValidator<PlaceOrderCommand>
{
    public PlaceOrderValidator()
    {
        RuleFor(c => c.PortfolioId).NotEmpty();
        RuleFor(c => c.Symbol).NotEmpty().MaximumLength(Symbol.MaxLength).Matches("^[A-Za-z][A-Za-z0-9.-]*$");
        RuleFor(c => c.Side).IsInEnum();
        RuleFor(c => c.Type).IsInEnum();
        RuleFor(c => c.Quantity).InclusiveBetween(1, Domain.Common.Quantity.MaxValue);
        RuleFor(c => c.IdempotencyKey).NotEmpty().MaximumLength(100).Matches("^[A-Za-z0-9._:-]+$");

        When(c => c.Type == OrderType.Limit, () =>
            RuleFor(c => c.LimitPrice).NotNull().GreaterThan(0m).PrecisionScale(18, Money.Scale, ignoreTrailingZeros: true));
        When(c => c.Type == OrderType.Market, () =>
            RuleFor(c => c.LimitPrice).Null().WithMessage("A market order must not have a limit price."));
    }
}

internal sealed class PlaceOrderHandler(
    IPortfolioRepository portfolios,
    IInstrumentRepository instruments,
    IOrderRepository orders,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    TimeProvider clock) : ICommandHandler<PlaceOrderCommand, OrderDto>
{
    public async Task<Result<OrderDto>> HandleAsync(PlaceOrderCommand command, CancellationToken cancellationToken)
    {
        var portfolio = await portfolios.GetAsync(new PortfolioId(command.PortfolioId), cancellationToken);
        if (portfolio is null || !currentUser.CanChange(portfolio.OwnerId))
        {
            return ApplicationErrors.PortfolioNotFound;
        }

        var instrument = await instruments.GetAsync(Symbol.Of(command.Symbol), cancellationToken);
        if (instrument is null)
        {
            return ApplicationErrors.UnknownInstrument;
        }

        var now = clock.GetUtcNow();
        var limitPrice = command.LimitPrice is { } price ? Money.Of(price, portfolio.Currency) : null;

        // Factory method on the aggregate: cash, holdings and limit checks happen before the order exists.
        var order = portfolio.PlaceOrder(instrument, command.Side, command.Type, Quantity.Of(command.Quantity), limitPrice, now);
        order.Accept(now);

        // Paper trading: a marketable order fills at once at the reference price; others stay open.
        PaperExecution.TryFill(portfolio, order, instrument, now);

        orders.Add(order);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return OrderDto.From(order, orders.GetVersion(order));
    }
}
