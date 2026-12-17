using System.Security.Claims;
using Ledgerline.Application.Abstractions;

namespace Ledgerline.Api.Http;

/// <summary>The caller's user id from the authenticated principal; <c>anonymous</c> until day 4 adds sign-in.</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public const string Anonymous = "anonymous";

    public string Id => accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? Anonymous;
}
