using Microsoft.AspNetCore.Identity;

namespace Ledgerline.Infrastructure.Identity;

/// <summary>An account. Its <c>Id</c> is the owner id stored on portfolios.</summary>
public sealed class ApplicationUser : IdentityUser;
