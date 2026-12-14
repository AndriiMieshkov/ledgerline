namespace Ledgerline.Infrastructure;

public static class HealthCheckTags
{
    /// <summary>Checks that must pass before the API takes traffic.</summary>
    public const string Ready = "ready";
}
