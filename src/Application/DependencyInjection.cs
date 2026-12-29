using FluentValidation;
using Ledgerline.Application.Abstractions;
using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Application.Alerts;
using Ledgerline.Application.Common;
using Ledgerline.Application.Instruments;
using Ledgerline.Application.Orders;
using Ledgerline.Application.Pipeline;
using Ledgerline.Application.Portfolios;
using Ledgerline.Domain.Orders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Ledgerline.Application;

public static class DependencyInjection
{
    /// <summary>Registers use-case handlers and their pipeline. Called once from the Api composition root.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IdempotencyContext>();
        services.AddValidatorsFromAssemblyContaining<PlaceOrderValidator>(ServiceLifetime.Singleton, includeInternalTypes: true);

        services.AddCommand<PlaceOrderCommand, OrderDto, PlaceOrderHandler>();
        services.AddCommand<CancelOrderCommand, OrderDto, CancelOrderHandler>();
        services.AddCommand<CreatePriceAlertCommand, PriceAlertDto, CreatePriceAlertHandler>();
        services.AddCommand<DeletePriceAlertCommand, bool, DeletePriceAlertHandler>();

        // System commands, sent by the price simulator; no endpoint exposes them.
        services.AddCommand<AdvancePricesCommand, IReadOnlyList<InstrumentDto>, AdvancePricesHandler>();
        services.AddCommand<FillRestingOrderCommand, bool, FillRestingOrderHandler>();
        services.AddCommand<TriggerPriceAlertsCommand, int, TriggerPriceAlertsHandler>();

        // Sent by the value recorder; no endpoint exposes it either.
        services.AddCommand<RecordPortfolioValuesCommand, int, RecordPortfolioValuesHandler>();

        services.AddQuery<ListPortfoliosQuery, IReadOnlyList<PortfolioDto>, ListPortfoliosHandler>();
        services.AddQuery<GetPortfolioQuery, PortfolioDto, GetPortfolioHandler>();
        services.AddQuery<GetValueHistoryQuery, ValueHistoryDto, GetValueHistoryHandler>();
        services.AddQuery<GetOrderQuery, OrderDto, GetOrderHandler>();
        services.AddQuery<ListOrdersQuery, PagedList<OrderDto>, ListOrdersHandler>();
        services.AddQuery<ListInstrumentsQuery, IReadOnlyList<InstrumentDto>, ListInstrumentsHandler>();
        services.AddQuery<ListPriceAlertsQuery, IReadOnlyList<PriceAlertDto>, ListPriceAlertsHandler>();

        services.AddScoped<OrderAuditTrail>();
        services.AddScoped<IDomainEventHandler<OrderPlaced>>(sp => sp.GetRequiredService<OrderAuditTrail>());
        services.AddScoped<IDomainEventHandler<OrderAccepted>>(sp => sp.GetRequiredService<OrderAuditTrail>());
        services.AddScoped<IDomainEventHandler<OrderFilled>>(sp => sp.GetRequiredService<OrderAuditTrail>());
        services.AddScoped<IDomainEventHandler<OrderCancelled>>(sp => sp.GetRequiredService<OrderAuditTrail>());
        services.AddScoped<IDomainEventHandler<OrderRejected>>(sp => sp.GetRequiredService<OrderAuditTrail>());

        return services;
    }

    /// <summary>
    /// The command pipeline, outermost first:
    /// logging → validation → transaction → idempotency → audit → domain errors → handler.
    /// <list type="bullet">
    /// <item>Logging sees every outcome, including validation failures.</item>
    /// <item>Validation runs before a transaction is opened, so bad input costs no database work.</item>
    /// <item>Idempotency runs inside the transaction: the key, the order and the stored response commit together.</item>
    /// <item>Audit runs inside idempotency, so a replay is not audited twice.</item>
    /// <item>Domain errors are converted innermost, so audit sees broken rules as failed results.</item>
    /// </list>
    /// The decorators are composed below from the inside out.
    /// </summary>
    private static void AddCommand<TCommand, TResponse, THandler>(this IServiceCollection services)
        where TCommand : ICommand<TResponse>
        where THandler : class, ICommandHandler<TCommand, TResponse>
    {
        services.AddScoped<THandler>();
        services.AddScoped<ICommandHandler<TCommand, TResponse>>(sp =>
        {
            ICommandHandler<TCommand, TResponse> handler = sp.GetRequiredService<THandler>();
            var unitOfWork = sp.GetRequiredService<IUnitOfWork>();
            var currentUser = sp.GetRequiredService<ICurrentUser>();
            var logger = sp.GetRequiredService<ILogger<TCommand>>();

            handler = new DomainErrorDecorator<TCommand, TResponse>(handler, unitOfWork);
            handler = new AuditDecorator<TCommand, TResponse>(
                handler, sp.GetRequiredService<IAuditLog>(), unitOfWork, currentUser,
                sp.GetRequiredService<IRequestCorrelation>(), sp.GetRequiredService<TimeProvider>());
            handler = new IdempotencyDecorator<TCommand, TResponse>(
                handler, sp.GetRequiredService<IIdempotencyStore>(), currentUser, sp.GetRequiredService<IdempotencyContext>(), logger);
            handler = new TransactionDecorator<TCommand, TResponse>(handler, unitOfWork);
            handler = new ValidationCommandDecorator<TCommand, TResponse>(handler, sp.GetServices<IValidator<TCommand>>());
            handler = new LoggingCommandDecorator<TCommand, TResponse>(handler, logger);
            return handler;
        });
    }

    /// <summary>The query pipeline: logging → validation → handler. Queries never open a write transaction.</summary>
    private static void AddQuery<TQuery, TResponse, THandler>(this IServiceCollection services)
        where TQuery : IQuery<TResponse>
        where THandler : class, IQueryHandler<TQuery, TResponse>
    {
        services.AddScoped<THandler>();
        services.AddScoped<IQueryHandler<TQuery, TResponse>>(sp =>
        {
            IQueryHandler<TQuery, TResponse> handler = sp.GetRequiredService<THandler>();
            handler = new ValidationQueryDecorator<TQuery, TResponse>(handler, sp.GetServices<IValidator<TQuery>>());
            handler = new LoggingQueryDecorator<TQuery, TResponse>(handler, sp.GetRequiredService<ILogger<TQuery>>());
            return handler;
        });
    }
}
