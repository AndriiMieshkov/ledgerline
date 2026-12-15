using Ledgerline.Domain.Primitives;

namespace Ledgerline.Domain.Orders;

/// <summary>
/// State pattern: each status is an object that knows which transitions it allows.
/// The base class rejects everything, so a status allows only what it overrides.
/// </summary>
internal abstract class OrderState
{
    public abstract OrderStatus Status { get; }

    public virtual OrderStatus Accept() => throw Invalid(nameof(Accept));

    public virtual OrderStatus Fill() => throw Invalid(nameof(Fill));

    public virtual OrderStatus Cancel() => throw Invalid(nameof(Cancel));

    public virtual OrderStatus Reject() => throw Invalid(nameof(Reject));

    public static OrderState For(OrderStatus status) => status switch
    {
        OrderStatus.New => NewState.Instance,
        OrderStatus.Accepted => AcceptedState.Instance,
        OrderStatus.Filled => TerminalState.Filled,
        OrderStatus.Cancelled => TerminalState.Cancelled,
        OrderStatus.Rejected => TerminalState.Rejected,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown order status."),
    };

    private DomainException Invalid(string action) => new(OrderErrors.InvalidTransition(Status, action));

    private sealed class NewState : OrderState
    {
        public static readonly NewState Instance = new();

        public override OrderStatus Status => OrderStatus.New;

        public override OrderStatus Accept() => OrderStatus.Accepted;

        public override OrderStatus Cancel() => OrderStatus.Cancelled;

        public override OrderStatus Reject() => OrderStatus.Rejected;
    }

    private sealed class AcceptedState : OrderState
    {
        public static readonly AcceptedState Instance = new();

        public override OrderStatus Status => OrderStatus.Accepted;

        public override OrderStatus Fill() => OrderStatus.Filled;

        public override OrderStatus Cancel() => OrderStatus.Cancelled;
    }

    private sealed class TerminalState(OrderStatus status) : OrderState
    {
        public static readonly TerminalState Filled = new(OrderStatus.Filled);
        public static readonly TerminalState Cancelled = new(OrderStatus.Cancelled);
        public static readonly TerminalState Rejected = new(OrderStatus.Rejected);

        public override OrderStatus Status => status;
    }
}
