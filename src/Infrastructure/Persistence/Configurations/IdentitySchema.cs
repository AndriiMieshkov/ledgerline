using Ledgerline.Application.Abstractions;
using Ledgerline.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Ledgerline.Infrastructure.Persistence.Configurations;

/// <summary>Identity tables live in their own <c>auth</c> schema, apart from the trading data.</summary>
internal static class IdentitySchema
{
    public const string Name = "auth";

    // Fixed values so the seed data never changes between migrations.
    private const string SeedConcurrencyStamp = "8d3f2a51-6c1e-4f7b-9a0d-2b5c7e9f1a34";

    public static void Configure(ModelBuilder builder)
    {
        builder.Entity<ApplicationUser>().ToTable("Users", Name);
        builder.Entity<IdentityRole>().ToTable("Roles", Name);
        builder.Entity<IdentityUserRole<string>>().ToTable("UserRoles", Name);
        builder.Entity<IdentityUserClaim<string>>().ToTable("UserClaims", Name);
        builder.Entity<IdentityUserLogin<string>>().ToTable("UserLogins", Name);
        builder.Entity<IdentityUserToken<string>>().ToTable("UserTokens", Name);
        builder.Entity<IdentityRoleClaim<string>>().ToTable("RoleClaims", Name);

        builder.Entity<IdentityRole>().HasData(Roles.All.Select(role => new IdentityRole
        {
            Id = role,
            Name = role,
            NormalizedName = role.ToUpperInvariant(),
            ConcurrencyStamp = SeedConcurrencyStamp,
        }));

        builder.Entity<RefreshToken>(token =>
        {
            token.ToTable("RefreshTokens", Name);
            token.HasKey(t => t.Id);
            token.Property(t => t.Id).ValueGeneratedNever();
            token.Property(t => t.TokenHash).HasMaxLength(32).IsFixedLength();
            token.HasIndex(t => t.TokenHash).IsUnique();
            token.HasIndex(t => t.FamilyId);
            token.Property(t => t.RevokedReason).HasMaxLength(64).IsUnicode(false);
            token.HasOne<ApplicationUser>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
