namespace Ledgerline.Domain.Primitives;

/// <summary>Thrown when an operation would break an invariant. Carries a coded, client-safe error.</summary>
public sealed class DomainException : Exception
{
    public DomainException(DomainError error)
        : base(error?.Message)
    {
        ArgumentNullException.ThrowIfNull(error);
        Error = error;
    }

    public DomainError Error { get; }
}
