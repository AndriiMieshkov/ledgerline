using Ledgerline.Application.Abstractions;
using Ledgerline.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Ledgerline.Infrastructure.Identity;

/// <summary>
/// Demo accounts for local development. Enabled only by the Development configuration; no other
/// environment has a password to seed with.
/// </summary>
public sealed class DemoDataOptions
{
    public const string SectionName = "DemoData";

    public bool Enabled { get; init; }

    public string Password { get; init; } = string.Empty;
}

public static class DemoData
{
    public const string Domain = "demo.ledgerline.dev";

    private static readonly DemoPortfolio.Purchase[] TraderPurchases =
    [
        new("MSFT", 55, DaysAgo: 6.8), new("AAPL", 75, DaysAgo: 6.1), new("NVDA", 120, DaysAgo: 4.3), new("JPM", 30, DaysAgo: 1.9),
    ];

    private static readonly DemoPortfolio.Purchase[] ViewerPurchases =
    [
        new("BRK.B", 60, DaysAgo: 6.7), new("GOOGL", 90, DaysAgo: 5.2), new("AMZN", 55, DaysAgo: 3.4),
    ];

    /// <summary>Creates one user per role and their portfolios. Safe to run on every start.</summary>
    public static async Task SeedDemoDataAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);

        await using var scope = services.CreateAsyncScope();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<DemoDataOptions>>().Value;
        if (!options.Enabled || string.IsNullOrEmpty(options.Password))
        {
            return;
        }

        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<LedgerlineDbContext>();
        var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();

        // Several instances may start at once; an application lock makes them seed one after another.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync(
            "EXEC sp_getapplock @Resource = N'ledgerline-demo-seed', @LockMode = N'Exclusive', @LockOwner = N'Transaction'",
            cancellationToken);

        var instruments = await db.Instruments.AsNoTracking().ToListAsync(cancellationToken);
        foreach (var role in Roles.All)
        {
            var user = await EnsureUserAsync(users, $"{role}@{Domain}", options.Password, role);
            if (role != Roles.Admin && !await db.Portfolios.AnyAsync(p => p.OwnerId == user.Id, cancellationToken))
            {
                var (name, purchases, seed) = role == Roles.Trader ? ("Growth", TraderPurchases, 1) : ("Long-term", ViewerPurchases, 2);
                DemoPortfolio.Add(db, user.Id, name, purchases, instruments, seed, now);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task<ApplicationUser> EnsureUserAsync(UserManager<ApplicationUser> users, string email, string password, string role)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
            Ensure(await users.CreateAsync(user, password));
        }

        if (!await users.IsInRoleAsync(user, role))
        {
            Ensure(await users.AddToRoleAsync(user, role));
        }

        return user;
    }

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException("Demo data could not be seeded: " + string.Join("; ", result.Errors.Select(e => e.Code)));
        }
    }
}
