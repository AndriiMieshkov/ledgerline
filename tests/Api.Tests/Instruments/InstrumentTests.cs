using System.Net.Http.Json;
using Ledgerline.Api.Tests.Orders;
using Ledgerline.Application.Abstractions;
using Ledgerline.Application.Common;

namespace Ledgerline.Api.Tests.Instruments;

public sealed class InstrumentTests(ApiFactory api)
{
    [Fact]
    public async Task Lists_the_seeded_instruments_by_symbol_with_reference_prices()
    {
        var (client, _) = await api.SignedInAsync(Roles.Viewer);

        var instruments = await client.GetFromJsonAsync<List<InstrumentDto>>(
            "/api/v1/instruments", ApiFactory.Json, TestContext.Current.CancellationToken);

        Assert.Equal(8, instruments!.Count);
        Assert.Equal(instruments.Select(i => i.Symbol).Order(StringComparer.Ordinal), instruments.Select(i => i.Symbol));
        var msft = Assert.Single(instruments, i => i.Symbol == "MSFT");
        Assert.Equal(("Microsoft Corp.", OrderClient.MsftReference, "USD"), (msft.Name, msft.ReferencePrice.Amount, msft.ReferencePrice.Currency));
    }
}
