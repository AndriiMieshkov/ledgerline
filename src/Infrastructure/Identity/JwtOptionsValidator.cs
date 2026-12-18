using Microsoft.Extensions.Options;

namespace Ledgerline.Infrastructure.Identity;

/// <summary>Fails startup on a weak or incomplete token configuration instead of issuing weak tokens.</summary>
internal sealed class JwtOptionsValidator : IValidateOptions<JwtOptions>
{
    public const int MinimumKeyBytes = 32;

    public ValidateOptionsResult Validate(string? name, JwtOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var failures = new List<string>();

        if (options.SigningKeys.Count == 0)
        {
            failures.Add("Jwt:SigningKeys must contain at least one key.");
        }

        foreach (var key in options.SigningKeys)
        {
            if (string.IsNullOrWhiteSpace(key.Id))
            {
                failures.Add("Every Jwt:SigningKeys entry needs an Id.");
            }

            if (Decode(key.Secret) is not { Length: >= MinimumKeyBytes })
            {
                failures.Add($"Jwt signing key '{key.Id}' must be base64 and at least {MinimumKeyBytes} bytes.");
            }
        }

        if (options.SigningKeys.Select(k => k.Id).Distinct(StringComparer.Ordinal).Count() != options.SigningKeys.Count)
        {
            failures.Add("Jwt:SigningKeys ids must be unique.");
        }

        if (!options.SigningKeys.Any(k => string.Equals(k.Id, options.ActiveKeyId, StringComparison.Ordinal)))
        {
            failures.Add("Jwt:ActiveKeyId must name one of Jwt:SigningKeys.");
        }

        if (options.AccessTokenLifetime < TimeSpan.FromMinutes(1) || options.AccessTokenLifetime > TimeSpan.FromMinutes(15))
        {
            failures.Add("Jwt:AccessTokenLifetime must be between 1 and 15 minutes.");
        }

        if (options.ClockSkew > TimeSpan.FromMinutes(1))
        {
            failures.Add("Jwt:ClockSkew must be at most one minute.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    internal static byte[]? Decode(string secret)
    {
        try
        {
            return Convert.FromBase64String(secret);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
