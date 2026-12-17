using System.Text.Json;
using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Application.Common;
using Ledgerline.Domain.Primitives;
using Microsoft.AspNetCore.Mvc;

namespace Ledgerline.Api.Http;

/// <summary>
/// The single place that decides HTTP status codes: for expected failures (<see cref="Error"/>) and
/// for exceptions. Every error response is RFC 9457 ProblemDetails with a stable <c>code</c>.
/// </summary>
internal static class ProblemMapping
{
    public const string UnexpectedErrorCode = "server.unexpected";

    public static int StatusFor(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.Rule => StatusCodes.Status422UnprocessableEntity,
        _ => StatusCodes.Status500InternalServerError,
    };

    /// <summary>Maps an exception to (status, code, client-safe title). Unknown exceptions never leak details.</summary>
    public static (int Status, string Code, string Title) ForException(Exception exception) => exception switch
    {
        ConcurrencyConflictException => (StatusCodes.Status409Conflict, "concurrency.conflict",
            "The resource was changed by someone else. Reload it and try again."),
        BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge } => (StatusCodes.Status413PayloadTooLarge,
            "request.too_large", "The request body is too large."),
        BadHttpRequestException bad => (bad.StatusCode, "request.malformed", "The request could not be read."),
        DomainException domain => (StatusCodes.Status422UnprocessableEntity, domain.Error.Code, domain.Error.Message),
        _ => (StatusCodes.Status500InternalServerError, UnexpectedErrorCode, "An unexpected error occurred."),
    };

    public static IResult ToProblem(this Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        var extensions = new Dictionary<string, object?> { ["code"] = error.Code };

        if (error.Fields is { } fields)
        {
            var camelCased = fields.ToDictionary(f => JsonNamingPolicy.CamelCase.ConvertName(f.Key), f => f.Value, StringComparer.Ordinal);
            return TypedResults.ValidationProblem(camelCased, title: error.Message, extensions: extensions);
        }

        return TypedResults.Problem(new ProblemDetails
        {
            Status = StatusFor(error.Type),
            Title = error.Message,
            Extensions = extensions,
        });
    }
}
