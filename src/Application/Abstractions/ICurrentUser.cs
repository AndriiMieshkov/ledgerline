namespace Ledgerline.Application.Abstractions;

/// <summary>Who is making the request, from the validated access token.</summary>
public interface ICurrentUser
{
    string Id { get; }

    bool IsInRole(string role);
}
