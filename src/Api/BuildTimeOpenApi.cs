using System.Reflection;

namespace Ledgerline.Api;

/// <summary>
/// <c>dotnet build</c> starts the app briefly, without a server, to write the OpenAPI document.
/// That run needs no database and no real keys, so it gets placeholders that pass validation.
/// </summary>
internal static class BuildTimeOpenApi
{
    public static bool IsRunning { get; } = Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";

    public static IReadOnlyDictionary<string, string?> PlaceholderSettings { get; } = new Dictionary<string, string?>
    {
        ["Database:ConnectionString"] = "Server=openapi-build-placeholder",
        ["Jwt:ActiveKeyId"] = "openapi-build",
        ["Jwt:SigningKeys:0:Id"] = "openapi-build",
        ["Jwt:SigningKeys:0:Secret"] = Convert.ToBase64String(new byte[32]),
        ["DemoData:Enabled"] = "false",
        ["PriceSimulator:Enabled"] = "false",
        ["ValueRecorder:Enabled"] = "false",
    };
}
