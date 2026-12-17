using FluentValidation;
using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Common;

namespace Ledgerline.Application.Pipeline;

/// <summary>Rejects invalid input before any database work. Failures carry every failing field.</summary>
internal sealed class ValidationCommandDecorator<TCommand, TResponse>(
    ICommandHandler<TCommand, TResponse> inner, IEnumerable<IValidator<TCommand>> validators) : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    public async Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken) =>
        await RequestValidation.ValidateAsync(validators, command, cancellationToken) is { } error
            ? error
            : await inner.HandleAsync(command, cancellationToken);
}

internal sealed class ValidationQueryDecorator<TQuery, TResponse>(
    IQueryHandler<TQuery, TResponse> inner, IEnumerable<IValidator<TQuery>> validators) : IQueryHandler<TQuery, TResponse>
    where TQuery : IQuery<TResponse>
{
    public async Task<Result<TResponse>> HandleAsync(TQuery query, CancellationToken cancellationToken) =>
        await RequestValidation.ValidateAsync(validators, query, cancellationToken) is { } error
            ? error
            : await inner.HandleAsync(query, cancellationToken);
}

internal static class RequestValidation
{
    public static async Task<Error?> ValidateAsync<T>(IEnumerable<IValidator<T>> validators, T request, CancellationToken cancellationToken)
    {
        var failures = new List<FluentValidation.Results.ValidationFailure>();
        foreach (var validator in validators)
        {
            var result = await validator.ValidateAsync(request, cancellationToken);
            failures.AddRange(result.Errors);
        }

        return failures.Count == 0
            ? null
            : Error.Validation(failures
                .GroupBy(f => f.PropertyName, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Select(f => f.ErrorMessage).Distinct(StringComparer.Ordinal).ToArray(), StringComparer.Ordinal));
    }
}
