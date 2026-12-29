using System.Net;
using System.Net.Http.Json;
using Ledgerline.Application.Abstractions;
using Ledgerline.Application.Abstractions.Messaging;
using Ledgerline.Application.Abstractions.Persistence;
using Ledgerline.Application.Common;
using Ledgerline.Application.Portfolios;
using Ledgerline.Domain.Common;
using Ledgerline.Domain.Portfolios;
using Ledgerline.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Ledgerline.Api.Tests.Portfolios;

/// <summary>One database for this class: the recorder stores a value for every portfolio it finds.</summary>
public sealed class ValuesDatabase(ApiFactory api) : IAsyncLifetime
{
    public ApiFactory Api => api;

    public string ConnectionString { get; private set; } = string.Empty;

    public async ValueTask InitializeAsync() => ConnectionString = await api.CreateDatabaseAsync("LedgerlineValues");

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

public sealed class ValueHistoryTests(ApiFactory api, ValuesDatabase values) : IClassFixture<ValuesDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(1, new[] { 1, 2, 3, 4, 5 })]
    [InlineData(10, new[] { 1, 3, 4, 5 })]
    [InlineData(60, new[] { 3, 5 })]
    public async Task History_keeps_the_last_value_of_each_step_oldest_first(int stepMinutes, int[] expected)
    {
        var user = await api.CreateUserAsync(Roles.Viewer);
        var portfolioId = await api.CreatePortfolioAsync(user.Id);
        var noon = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
        await StoreAsync(portfolioId, (noon.AddMinutes(-1), 9), (noon, 1), (noon.AddMinutes(10), 2), (noon.AddMinutes(19), 3),
            (noon.AddMinutes(60), 4), (noon.AddMinutes(119), 5));

        await using var scope = api.Services.CreateAsyncScope();
        var points = await scope.ServiceProvider.GetRequiredService<IPortfolioQueries>().ListValuesAsync(portfolioId, user.Id, noon, stepMinutes, Ct);

        Assert.Equal(expected.Select(v => (decimal)v), points!.Select(p => p.Value));
    }

    [Theory]
    [InlineData(ValueRange.Hour, 1, new[] { 3 })]
    [InlineData(ValueRange.Day, 10, new[] { 2, 3 })]
    [InlineData(ValueRange.Week, 60, new[] { 1, 2, 3 })]
    public async Task Each_range_looks_back_its_own_length(ValueRange range, int stepMinutes, int[] expected)
    {
        var (client, user) = await api.SignedInAsync(Roles.Viewer);
        var portfolioId = await api.CreatePortfolioAsync(user.Id);
        var now = ValueSnapshot.Minute(DateTimeOffset.UtcNow);
        await StoreAsync(portfolioId, (now.AddDays(-8), 9), (now.AddDays(-3), 1), (now.AddHours(-5), 2), (now.AddMinutes(-5), 3));

        var history = await client.GetFromJsonAsync<ValueHistoryDto>(
            $"/api/v1/portfolios/{portfolioId}/value-history?range={range}", ApiFactory.Json, Ct);

        Assert.Equal((range, stepMinutes), (history!.Range, history.StepMinutes));
        Assert.Equal(expected.Select(v => (decimal)v), history.Points.Select(p => p.Value));
    }

    [Fact]
    public async Task The_range_defaults_to_a_day_and_an_unused_portfolio_has_no_points()
    {
        var (client, user) = await api.SignedInAsync(Roles.Viewer);
        var portfolioId = await api.CreatePortfolioAsync(user.Id);

        var history = await client.GetFromJsonAsync<ValueHistoryDto>($"/api/v1/portfolios/{portfolioId}/value-history", ApiFactory.Json, Ct);

        Assert.Equal(ValueRange.Day, history!.Range);
        Assert.Empty(history.Points);
    }

    [Theory]
    [InlineData("99")]
    [InlineData("Decade")]
    public async Task An_unknown_range_is_400(string range)
    {
        var (client, user) = await api.SignedInAsync(Roles.Viewer);
        var portfolioId = await api.CreatePortfolioAsync(user.Id);

        var response = await client.GetAsync($"/api/v1/portfolios/{portfolioId}/value-history?range={range}", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_recorder_stores_each_portfolio_once_a_minute_and_deletes_what_no_chart_shows()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 1, 12, 0, 30, TimeSpan.Zero));
        await using var server = values.Api.With(builder =>
        {
            builder.UseSetting("Database:ConnectionString", values.ConnectionString);
            builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(clock));
        });
        var ids = await QueryAsync(server, async db =>
        {
            Portfolio[] portfolios = [Funded(1_000m), Funded(2_000m)];
            db.Portfolios.AddRange(portfolios);
            db.ValueSnapshots.Add(ValueSnapshot.Take(portfolios[0], new Dictionary<Symbol, Money>(), clock.GetUtcNow().AddDays(-7).AddMinutes(-2)));
            await db.SaveChangesAsync(Ct);
            return portfolios.Select(p => p.Id).ToArray();
        });

        Assert.Equal(2, await RecordAsync(server));
        Assert.Equal(0, await RecordAsync(server)); // The same minute, for example after a restart.
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(2, await RecordAsync(server));

        var stored = await QueryAsync(server, db => db.ValueSnapshots.AsNoTracking().OrderBy(s => s.TakenAt).ToListAsync(Ct));
        var noon = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal([noon, noon.AddMinutes(1)], stored.Where(s => s.PortfolioId == ids[0]).Select(s => s.TakenAt));
        Assert.Equal([2_000m, 2_000m], stored.Where(s => s.PortfolioId == ids[1]).Select(s => s.Value.Amount));
    }

    private Task<int> StoreAsync(Guid portfolioId, params (DateTimeOffset At, int Value)[] snapshots) => api.QueryAsync(async db =>
    {
        foreach (var (at, value) in snapshots)
        {
            await db.Database.ExecuteSqlAsync(
                $"INSERT INTO ValueSnapshots (PortfolioId, TakenAt, ValueAmount, ValueCurrency) VALUES ({portfolioId}, {at}, {value}, 'USD')", Ct);
        }

        return snapshots.Length;
    });

    private static Portfolio Funded(decimal cash) =>
        Portfolio.Open($"values-{Guid.NewGuid():N}", "Test", Money.Of(cash, Currency.Usd), Money.Of(50_000m, Currency.Usd), DateTimeOffset.UtcNow);

    private static async Task<int> RecordAsync(WebApplicationFactory<Program> server)
    {
        await using var scope = server.Services.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<RecordPortfolioValuesCommand, int>>();
        return (await handler.HandleAsync(new RecordPortfolioValuesCommand(), Ct)).Value;
    }

    private static async Task<T> QueryAsync<T>(WebApplicationFactory<Program> server, Func<LedgerlineDbContext, Task<T>> query)
    {
        await using var scope = server.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<LedgerlineDbContext>());
    }
}
