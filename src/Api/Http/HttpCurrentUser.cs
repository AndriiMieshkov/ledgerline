using Ledgerline.Application.Abstractions;
using Ledgerline.Infrastructure.Identity;

namespace Ledgerline.Api.Http;

/// <summary>The caller from the validated access token: <c>sub</c> is the user id, <c>role</c> the roles.</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public const string Anonymous = "anonymous";

    public string Id => accessor.HttpContext?.User.FindFirst(AccessTokenIssuer.SubjectClaim)?.Value ?? Anonymous;

    public bool IsInRole(string role) => accessor.HttpContext?.User.IsInRole(role) ?? false;
}
