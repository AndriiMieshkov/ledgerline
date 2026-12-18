namespace Ledgerline.Application.Abstractions;

/// <summary>
/// The three roles. A viewer reads their own portfolios; a trader also places and cancels orders on
/// them; an admin reads every portfolio but does not trade.
/// </summary>
public static class Roles
{
    public const string Viewer = "viewer";
    public const string Trader = "trader";
    public const string Admin = "admin";

    public static readonly IReadOnlyList<string> All = [Viewer, Trader, Admin];
}
