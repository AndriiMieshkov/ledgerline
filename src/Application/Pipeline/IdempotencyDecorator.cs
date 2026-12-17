using System.Security.Cryptography;
using System.Text.Json;
using Ledgerline.Application.Abstractions;
using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Application.Common;
using Microsoft.Extensions.Logging;

namespace Ledgerline.Application.Pipeline;

/// <summary>
/// Idempotent Receiver. The first request with a key runs and its outcome is stored in the same
/// transaction; a retry with the same key and body gets the stored outcome; the same key with a
/// different body is refused. Keys are scoped to the caller and the operation.
/// </summary>
internal sealed class IdempotencyDecorator<TCommand, TResponse>(
    ICommandHandler<TCommand, TResponse> inner,
    IIdempotencyStore store,
    ICurrentUser currentUser,
    IdempotencyContext context,
    ILogger<TCommand> logger) : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        if (command is not IIdempotentCommand idempotent)
        {
            return await inner.HandleAsync(command, cancellationToken);
        }

        var scope = $"{currentUser.Id}:{idempotent.IdempotencyScope}";
        var hash = Hash(command);

        var existing = await store.TryClaimAsync(scope, idempotent.IdempotencyKey, hash, cancellationToken);
        if (existing is not null)
        {
            return Replay(existing, hash, scope);
        }

        var result = await inner.HandleAsync(command, cancellationToken);
        await store.CompleteAsync(scope, idempotent.IdempotencyKey, JsonSerializer.Serialize(StoredOutcome.From(result), Json), cancellationToken);
        return result;
    }

    private Result<TResponse> Replay(IdempotencyRecord existing, string hash, string scope)
    {
        if (!string.Equals(existing.RequestHash, hash, StringComparison.Ordinal))
        {
            return ApplicationErrors.IdempotencyKeyReused;
        }

        if (existing.ResponseJson is null)
        {
            return Error.Conflict("idempotency.in_progress", "A request with this idempotency key is still being processed.");
        }

        context.Replayed = true;
        Log.Replayed(logger, typeof(TCommand).Name, scope);
        return JsonSerializer.Deserialize<StoredOutcome>(existing.ResponseJson, Json)!.ToResult();
    }

    /// <summary>SHA-256 of the command as JSON; the key itself is excluded from serialisation.</summary>
    private static string Hash(TCommand command) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(command, Json)));

    private sealed record StoredOutcome(TResponse? Value, Error? Error)
    {
        public static StoredOutcome From(Result<TResponse> result) =>
            result.IsSuccess ? new(result.Value, null) : new(default, result.Error);

        public Result<TResponse> ToResult() => Error is null ? Result.Success(Value!) : Result.Failure<TResponse>(Error);
    }
}
