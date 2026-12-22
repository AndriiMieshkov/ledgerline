namespace Ledgerline.Application.Abstractions;

/// <summary>Who is acting: the caller from the validated access token, or the system in background work.</summary>
public interface ICurrentUser
{
    /// <summary>The <see cref="Id"/> of background work. Never a user id, which are GUIDs.</summary>
    const string System = "system";

    string Id { get; }

    bool IsInRole(string role);
}
