using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Ledgerline.Infrastructure.Identity;

/// <summary>The configured keys as security keys, each tagged with its key id (<c>kid</c>).</summary>
public sealed class SigningKeyRing
{
    public SigningKeyRing(IOptions<JwtOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var settings = options.Value;

        ValidationKeys = [.. settings.SigningKeys.Select(k => new SymmetricSecurityKey(JwtOptionsValidator.Decode(k.Secret)!) { KeyId = k.Id })];
        var active = ValidationKeys.Single(k => k.KeyId == settings.ActiveKeyId);
        SigningCredentials = new SigningCredentials(active, SecurityAlgorithms.HmacSha256);
    }

    /// <summary>Every configured key; tokens signed by any of them validate.</summary>
    public IReadOnlyList<SecurityKey> ValidationKeys { get; }

    /// <summary>The active key; new tokens carry its id in the header.</summary>
    public SigningCredentials SigningCredentials { get; }
}
