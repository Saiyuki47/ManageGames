namespace ManageGames.Models;

/// <summary>
/// Entities carrying automatic audit timestamps. <see cref="Data.AppDbContext.SaveChanges(bool)"/> sets them, so
/// services never touch them; only SQL statements that bypass the change tracker set them themselves.
/// </summary>
public interface ITimestamped
{
    DateTime CreatedAt { get; set; }
    DateTime UpdatedAt { get; set; }
}
