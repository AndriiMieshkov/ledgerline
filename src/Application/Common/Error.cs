namespace Ledgerline.Application.Common;

/// <summary>How a failure should be understood by a caller. The API maps each kind to one HTTP status.</summary>
public enum ErrorType
{
    /// <summary>The request is malformed or incomplete.</summary>
    Validation,

    /// <summary>The thing asked for does not exist (or the caller may not know it exists).</summary>
    NotFound,

    /// <summary>The request clashes with the current state, for example a stale version.</summary>
    Conflict,

    /// <summary>The request is well-formed but breaks a business rule.</summary>
    Rule,
}

/// <summary>An expected failure: a stable code, a client-safe message and, for validation, the failing fields.</summary>
public sealed record Error(
    string Code,
    string Message,
    ErrorType Type,
    IReadOnlyDictionary<string, string[]>? Fields = null)
{
    public static Error Validation(IReadOnlyDictionary<string, string[]> fields) =>
        new("validation_failed", "One or more fields are invalid.", ErrorType.Validation, fields);

    public static Error NotFound(string code, string message) => new(code, message, ErrorType.NotFound);

    public static Error Conflict(string code, string message) => new(code, message, ErrorType.Conflict);

    public static Error Rule(string code, string message) => new(code, message, ErrorType.Rule);
}
