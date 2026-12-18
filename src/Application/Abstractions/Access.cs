namespace Ledgerline.Application.Abstractions;

/// <summary>
/// Resource-level access rules (protection against BOLA/IDOR). A resource the caller may not see is
/// reported as not found, so guessing ids reveals nothing about other users' data.
/// </summary>
public static class Access
{
    /// <summary>The owner id reads are restricted to; <c>null</c> for admins, who may read every portfolio.</summary>
    public static string? ReadScope(this ICurrentUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return user.IsInRole(Roles.Admin) ? null : user.Id;
    }

    /// <summary>Changes are allowed only to the owner; admins read but do not trade.</summary>
    public static bool CanChange(this ICurrentUser user, string ownerId)
    {
        ArgumentNullException.ThrowIfNull(user);
        return string.Equals(user.Id, ownerId, StringComparison.Ordinal);
    }
}
