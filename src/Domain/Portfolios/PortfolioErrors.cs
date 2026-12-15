using Ledgerline.Domain.Primitives;

namespace Ledgerline.Domain.Portfolios;

public static class PortfolioErrors
{
    public static readonly DomainError OwnerRequired =
        new("portfolio.owner_required", "A portfolio must have an owner.");

    public static readonly DomainError InvalidName =
        new("portfolio.invalid_name", $"Portfolio name is required and must be at most {Portfolio.MaxNameLength} characters.");

    public static readonly DomainError OpeningCashNegative =
        new("portfolio.opening_cash_negative", "Opening cash cannot be negative.");

    public static readonly DomainError InvalidPositionLimit =
        new("portfolio.invalid_position_limit", "The position limit must be positive and in the portfolio currency.");

    public static readonly DomainError InstrumentCurrencyMismatch =
        new("portfolio.instrument_currency_mismatch", "The instrument trades in a different currency from the portfolio.");

    public static readonly DomainError InsufficientCash =
        new("portfolio.insufficient_cash", "Not enough available cash for this order.");

    public static readonly DomainError InsufficientHoldings =
        new("portfolio.insufficient_holdings", "Not enough available shares to sell.");

    public static readonly DomainError PositionLimitExceeded =
        new("portfolio.position_limit_exceeded", "The order would take the position above the portfolio's limit.");

    public static readonly DomainError OrderNotInPortfolio =
        new("portfolio.order_not_in_portfolio", "The order does not belong to this portfolio.");
}
