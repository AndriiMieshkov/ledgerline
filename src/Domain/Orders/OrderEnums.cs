namespace Ledgerline.Domain.Orders;

public enum OrderSide
{
    Buy,
    Sell,
}

public enum OrderType
{
    Market,
    Limit,
}

public enum OrderStatus
{
    New,
    Accepted,
    Filled,
    Cancelled,
    Rejected,
}
