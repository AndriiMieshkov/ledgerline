using System.Security.Cryptography;
using System.Text;
using Ledgerline.Application.Abstractions.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Ledgerline.Infrastructure.Persistence.Idempotency;

internal sealed class IdempotencyStore(LedgerlineDbContext context, TimeProvider clock) : IIdempotencyStore
{
    private const int UniqueKeyViolation = 2627;
    private const int UniqueIndexViolation = 2601;

    public async Task<IdempotencyRecord?> TryClaimAsync(string scope, string key, string requestHash, CancellationToken cancellationToken)
    {
        var id = RecordId(scope, key);
        var record = new IdempotencyRecordEntity
        {
            Id = id,
            Scope = scope,
            Key = key,
            RequestHash = requestHash,
            CreatedAt = clock.GetUtcNow(),
        };

        // Insert first: the primary key is the lock. A concurrent duplicate blocks here until the
        // first transaction commits, then fails with a duplicate key and reads the stored outcome.
        context.Set<IdempotencyRecordEntity>().Add(record);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return null;
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: UniqueKeyViolation or UniqueIndexViolation })
        {
            context.Entry(record).State = EntityState.Detached;
            var existing = await context.Set<IdempotencyRecordEntity>().AsNoTracking()
                .SingleAsync(r => r.Id == id, cancellationToken);
            return new IdempotencyRecord(existing.RequestHash, existing.ResponseJson);
        }
    }

    public async Task CompleteAsync(string scope, string key, string responseJson, CancellationToken cancellationToken)
    {
        // The handler may have discarded tracked changes, so look the record up again.
        var record = await context.Set<IdempotencyRecordEntity>().FindAsync([RecordId(scope, key)], cancellationToken)
                     ?? throw new InvalidOperationException("The idempotency key was not claimed in this transaction.");

        record.ResponseJson = responseJson;
        record.CompletedAt = clock.GetUtcNow();
        await context.SaveChangesAsync(cancellationToken);
    }

    private static byte[] RecordId(string scope, string key) => SHA256.HashData(Encoding.UTF8.GetBytes($"{scope}\n{key}"));
}
