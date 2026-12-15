using Ledgerline.Domain.Orders;
using static Ledgerline.Domain.Tests.TestData;

namespace Ledgerline.Domain.Tests.Orders;

/// <summary>
/// The full transition table. Every (status, action) pair is either allowed below or must be rejected.
/// <code>
/// New ──accept──▶ Accepted ──fill──▶ Filled
///  │                 └─────cancel──▶ Cancelled
///  ├──cancel──▶ Cancelled
///  └──reject──▶ Rejected
/// </code>
/// </summary>
public sealed class OrderStateMachineTests
{
    public enum Transition { Accept, Fill, Cancel, Reject }

    private static readonly (OrderStatus From, Transition Via, OrderStatus To)[] Allowed =
    [
        (OrderStatus.New, Transition.Accept, OrderStatus.Accepted),
        (OrderStatus.New, Transition.Cancel, OrderStatus.Cancelled),
        (OrderStatus.New, Transition.Reject, OrderStatus.Rejected),
        (OrderStatus.Accepted, Transition.Fill, OrderStatus.Filled),
        (OrderStatus.Accepted, Transition.Cancel, OrderStatus.Cancelled),
    ];

    public static TheoryData<OrderStatus, Transition, OrderStatus> AllowedTransitions()
    {
        var data = new TheoryData<OrderStatus, Transition, OrderStatus>();
        foreach (var (from, via, to) in Allowed)
        {
            data.Add(from, via, to);
        }

        return data;
    }

    public static TheoryData<OrderStatus, Transition> IllegalTransitions()
    {
        var data = new TheoryData<OrderStatus, Transition>();
        foreach (var from in Enum.GetValues<OrderStatus>())
        {
            foreach (var via in Enum.GetValues<Transition>())
            {
                if (!Allowed.Any(t => t.From == from && t.Via == via))
                {
                    data.Add(from, via);
                }
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AllowedTransitions))]
    public void Allowed_transition_moves_to_the_expected_status(OrderStatus from, Transition via, OrderStatus to)
    {
        var order = OrderIn(from);

        Apply(order, via);

        Assert.Equal(to, order.Status);
        Assert.Equal(Now.AddMinutes(1), order.UpdatedAt);
    }

    [Theory]
    [MemberData(nameof(IllegalTransitions))]
    public void Illegal_transition_is_rejected_and_keeps_the_status(OrderStatus from, Transition via)
    {
        var order = OrderIn(from);

        DomainAssert.Violates(OrderErrors.InvalidTransition(from, via.ToString()), () => Apply(order, via));
        Assert.Equal(from, order.Status);
    }

    [Fact]
    public void Terminal_statuses_allow_no_transition()
    {
        var terminal = new[] { OrderStatus.Filled, OrderStatus.Cancelled, OrderStatus.Rejected };

        Assert.DoesNotContain(Allowed, t => terminal.Contains(t.From));
    }

    private static Order OrderIn(OrderStatus status)
    {
        var order = NewLimitBuy();
        switch (status)
        {
            case OrderStatus.New:
                break;
            case OrderStatus.Accepted:
                order.Accept(Now);
                break;
            case OrderStatus.Filled:
                order.Accept(Now);
                order.Fill(Usd(100m), Now);
                break;
            case OrderStatus.Cancelled:
                order.Cancel(Now);
                break;
            case OrderStatus.Rejected:
                order.Reject(OrderErrors.InvalidTransition(status, "test").Code, Now);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(status));
        }

        order.ClearDomainEvents();
        return order;
    }

    private static void Apply(Order order, Transition via)
    {
        var at = Now.AddMinutes(1);
        switch (via)
        {
            case Transition.Accept:
                order.Accept(at);
                break;
            case Transition.Fill:
                order.Fill(Usd(100m), at);
                break;
            case Transition.Cancel:
                order.Cancel(at);
                break;
            case Transition.Reject:
                order.Reject("risk.limit", at);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(via));
        }
    }
}
