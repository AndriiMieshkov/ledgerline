using Ledgerline.Api.Logging;
using Serilog.Events;
using Serilog.Parsing;

namespace Ledgerline.Api.Tests.Platform;

public sealed class SensitiveDataMaskingTests
{
    [Theory]
    [InlineData("Password")]
    [InlineData("refreshToken")]
    [InlineData("Authorization")]
    [InlineData("ConnectionString")]
    [InlineData("IdempotencyKey")]
    [InlineData("QueryString")]
    public void Sensitive_top_level_properties_are_masked(string name)
    {
        var logEvent = Event(new LogEventProperty(name, new ScalarValue("s3cr3t")));

        new SensitiveDataMasking().Enrich(logEvent, null!);

        Assert.Equal("\"***\"", logEvent.Properties[name].ToString());
    }

    [Fact]
    public void Sensitive_fields_inside_destructured_objects_are_masked()
    {
        var login = new StructureValue([
            new LogEventProperty("Email", new ScalarValue("a@example.com")),
            new LogEventProperty("Password", new ScalarValue("s3cr3t")),
        ]);
        var logEvent = Event(new LogEventProperty("Login", login));

        new SensitiveDataMasking().Enrich(logEvent, null!);

        var rendered = logEvent.Properties["Login"].ToString();
        Assert.DoesNotContain("s3cr3t", rendered, StringComparison.Ordinal);
        Assert.Contains("a@example.com", rendered, StringComparison.Ordinal);
    }

    [Fact]
    public void Ordinary_properties_are_left_alone()
    {
        var logEvent = Event(new LogEventProperty("Request", new ScalarValue("PlaceOrderCommand")));

        new SensitiveDataMasking().Enrich(logEvent, null!);

        Assert.Equal("\"PlaceOrderCommand\"", logEvent.Properties["Request"].ToString());
    }

    private static LogEvent Event(LogEventProperty property) =>
        new(DateTimeOffset.UtcNow, LogEventLevel.Information, null, new MessageTemplateParser().Parse("test"), [property]);
}
