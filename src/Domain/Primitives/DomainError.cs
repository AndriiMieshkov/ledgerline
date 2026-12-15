namespace Ledgerline.Domain.Primitives;

/// <summary>
/// A broken business rule. <see cref="Code"/> is stable and machine-readable; <see cref="Message"/>
/// is safe to show to a client and never contains internal details.
/// </summary>
public sealed record DomainError(string Code, string Message);
