using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Ledgerline.Api.Hubs;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using OpenTelemetry;
using OpenTelemetry.Trace;

namespace Ledgerline.Api.Tests.Platform;

/// <summary>
/// Activity sources are shared by the whole process, so the collector also sees the other tests'
/// requests. Each test finds its own by the correlation id it sent.
/// </summary>
public sealed class TelemetryTests(ApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_request_is_one_trace_from_the_endpoint_through_the_use_case_to_the_database()
    {
        var spans = new SpanCollector();
        await using var server = Server(spans);
        var (client, _) = await api.SignedInAsync("trader", server);

        var id = await GetAsync(client, "/api/v1/portfolios", HttpStatusCode.OK);

        var request = await spans.RequestAsync(id);
        var trace = spans.Trace(request);
        Assert.Equal("GET /api/v1/portfolios", request.DisplayName.TrimEnd('/'));
        var useCase = Assert.Single(trace, s => s.OperationName == "ListPortfoliosQuery");
        Assert.Equal(request.SpanId, useCase.ParentSpanId);
        Assert.Equal("ok", useCase.GetTagItem("ledgerline.outcome"));
        Assert.Contains(trace, s => s.ParentSpanId == useCase.SpanId && s.Kind == ActivityKind.Client);
    }

    [Fact]
    public async Task A_refused_use_case_shows_its_error_code_and_is_not_marked_as_failed()
    {
        var spans = new SpanCollector();
        await using var server = Server(spans);
        var (client, _) = await api.SignedInAsync("trader", server);

        var id = await GetAsync(client, $"/api/v1/portfolios/{Guid.NewGuid()}", HttpStatusCode.NotFound);

        var useCase = Assert.Single(spans.Trace(await spans.RequestAsync(id)), s => s.OperationName == "GetPortfolioQuery");
        Assert.Equal("portfolio.not_found", useCase.GetTagItem("ledgerline.outcome"));
        Assert.Equal(ActivityStatusCode.Unset, useCase.Status);
    }

    [Fact]
    public async Task Spans_never_hold_credentials_tokens_or_who_the_user_is()
    {
        var spans = new SpanCollector();
        await using var server = Server(spans);
        var user = await api.CreateUserAsync("trader");
        var client = ApiFactory.Client(server);
        var token = await ApiFactory.SignInAsync(client, user);
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);

        // The worst cases: a token in a query string and a failed sign-in.
        await client.GetAsync($"{PriceHub.Path}?access_token={token}", Ct);
        await client.PostAsJsonAsync("/api/v1/auth/login", new { email = user.Email, password = "Wrong-password-123" }, Ct);
        var id = await GetAsync(client, $"/api/v1/portfolios?access_token={token}", HttpStatusCode.OK);
        await spans.RequestAsync(id);

        var text = spans.Text();
        Assert.Contains("/api/v1/auth/login", text, StringComparison.Ordinal);
        Assert.Contains("SELECT", text, StringComparison.OrdinalIgnoreCase);
        foreach (var secret in new[] { token, user.Email, user.Email.ToUpperInvariant(), user.Password, "Wrong-password-123", user.Id })
        {
            Assert.DoesNotContain(secret, text, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("/health/live")]
    [InlineData(PriceHub.Path)]
    public async Task Health_probes_and_hub_connections_are_not_traced(string path)
    {
        var spans = new SpanCollector();
        await using var server = Server(spans);
        var (client, _) = await api.SignedInAsync("trader", server);

        var skipped = await GetAsync(client, path);
        await spans.RequestAsync(await GetAsync(client, "/api/v1/instruments", HttpStatusCode.OK));

        Assert.Null(spans.Request(skipped));
    }

    [Fact]
    public async Task Without_an_endpoint_nothing_is_collected()
    {
        await using var server = api.With(_ => { });

        _ = server.Server;

        Assert.Null(server.Services.GetService(typeof(TracerProvider)));
    }

    /// <summary>Nothing listens on the endpoint: exporting fails quietly and the API must not care.</summary>
    private WebApplicationFactory<Program> Server(SpanCollector spans) => api.With(builder =>
    {
        builder.UseSetting(Telemetry.EndpointSetting, "http://127.0.0.1:9");
        builder.ConfigureTestServices(services => services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddProcessor(spans)));
    });

    private static async Task<string> GetAsync(HttpClient client, string path, HttpStatusCode? expected = null)
    {
        var id = Guid.NewGuid().ToString("N");
        using var request = new HttpRequestMessage(HttpMethod.Get, path) { Headers = { { "X-Correlation-ID", id } } };
        using var response = await client.SendAsync(request, Ct);
        if (expected is { } status)
        {
            Assert.Equal(status, response.StatusCode);
        }

        return id;
    }

    private sealed class SpanCollector : BaseProcessor<Activity>
    {
        private readonly ConcurrentQueue<Activity> _ended = new();

        public override void OnEnd(Activity data) => _ended.Enqueue(data);

        public Activity? Request(string correlationId) =>
            _ended.FirstOrDefault(s => s.GetTagItem("ledgerline.correlation_id") as string == correlationId);

        /// <summary>A request's span ends just after the client has the response.</summary>
        public async Task<Activity> RequestAsync(string correlationId)
        {
            for (var attempt = 0; attempt < 100; attempt++)
            {
                if (Request(correlationId) is { } span)
                {
                    return span;
                }

                await Task.Delay(50, Ct);
            }

            throw new InvalidOperationException("The request was not traced.");
        }

        public IReadOnlyList<Activity> Trace(Activity request) => [.. _ended.Where(s => s.TraceId == request.TraceId)];

        public string Text() => string.Join('\n', _ended.Select(s =>
            $"{s.DisplayName} {s.StatusDescription} {string.Join(' ', s.TagObjects.Select(Pair))} {string.Join(' ', s.Baggage)} "
            + string.Join(' ', s.Events.Select(e => $"{e.Name} {string.Join(' ', e.Tags.Select(Pair))}"))));

        private static string Pair(KeyValuePair<string, object?> tag) => $"{tag.Key}={tag.Value}";
    }
}
