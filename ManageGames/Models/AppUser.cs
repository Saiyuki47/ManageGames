using Microsoft.AspNetCore.Identity;

namespace ManageGames.Models;

/// <summary>A user account, stored and managed by ASP.NET Core Identity.</summary>
public sealed class AppUser : IdentityUser<Guid>, ITimestamped
{
    /// <summary>
    /// Set for generated, admin-assigned and reset passwords: the user has to choose a new password before they
    /// can use the app.
    /// </summary>
    public bool MustChangePassword { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
