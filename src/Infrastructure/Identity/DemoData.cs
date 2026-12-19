using Ledgerline.Application.Abstractions;
using Ledgerline.Domain.Common;
using Ledgerline.Domain.Portfolios;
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

        foreach (var role in Roles.All)
        {
            var user = await EnsureUserAsync(users, $"{role}@{Domain}", options.Password, role);
            if (role != Roles.Admin && !await db.Portfolios.AnyAsync(p => p.OwnerId == user.Id, cancellationToken))
            {
                db.Portfolios.Add(Portfolio.Open(user.Id, role == Roles.Trader ? "Growth" : "Long-term",
                    Money.Of(100_000m, Currency.Usd), Money.Of(50_000m, Currency.Usd), now));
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
