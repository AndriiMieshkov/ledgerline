using System.ComponentModel.DataAnnotations;

namespace Ledgerline.Infrastructure.Persistence;

/// <summary>
/// Typed database settings. The connection string comes from user-secrets locally and from
/// the <c>Database__ConnectionString</c> environment variable in containers, never from appsettings.
/// </summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    [Required]
    public string ConnectionString { get; init; } = string.Empty;
}
