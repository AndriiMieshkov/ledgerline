namespace Ledgerline.Application.Abstractions.Persistence;

public interface IUnitOfWork
{
    /// <summary>Saves tracked changes. Throws <see cref="ConcurrencyConflictException"/> on a stale version.</summary>
    Task SaveChangesAsync(CancellationToken cancellationToken);

    Task<ITransaction> BeginTransactionAsync(CancellationToken cancellationToken);

    /// <summary>Forgets tracked, unsaved changes, so a failed use case cannot leak partial state into a later save.</summary>
    void DiscardChanges();
}

public interface ITransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}

/// <summary>Someone else changed the data since it was read. The API answers 409.</summary>
public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException()
        : base("The resource was changed by someone else.")
    {
    }

    public ConcurrencyConflictException(string message)
        : base(message)
    {
    }

    public ConcurrencyConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
