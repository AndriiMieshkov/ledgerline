using Ledgerline.Domain.Auditing;
using Microsoft.EntityFrameworkCore;
using static Ledgerline.Infrastructure.Tests.TestData;

namespace Ledgerline.Infrastructure.Tests.Persistence;

public sealed class IntegrityTests(SqlServerFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Audit_entries_cannot_be_deleted_through_the_context()
    {
        await using var context = database.CreateContext();
        var entry = AuditEntry.Record(Now, "user-1", "order.placed", "Order", Guid.NewGuid().ToString(), correlationId: null);
        context.AuditEntries.Add(entry);
        await context.SaveChangesAsync(Ct);

        context.AuditEntries.Remove(entry);

        await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Database_rejects_negative_cash_even_if_the_domain_is_bypassed()
    {
        await using var context = database.CreateContext();
        var portfolio = NewPortfolio();
        context.Portfolios.Add(portfolio);
        await context.SaveChangesAsync(Ct);

        var bypass = () => context.Database.ExecuteSqlAsync(
            $"UPDATE Portfolios SET CashAmount = -1 WHERE Id = {portfolio.Id.Value}", Ct);

        var error = await Assert.ThrowsAnyAsync<Microsoft.Data.SqlClient.SqlException>(bypass);
        Assert.Contains("CK_Portfolios", error.Message, StringComparison.Ordinal);
    }
}
