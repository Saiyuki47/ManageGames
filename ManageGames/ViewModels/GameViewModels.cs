using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using ManageGames.Services;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ManageGames.ViewModels;

/// <summary>The game list and the wishlist share one view.</summary>
public sealed class GameListViewModel
{
    public IReadOnlyList<GameListItem> Games { get; set; } = [];
    public string? Search { get; set; }
    public bool IsWishlist { get; set; }
}

/// <summary>Add and edit form of a game; <see cref="Id"/> is null while adding.</summary>
public sealed class GameFormViewModel
{
    public int? Id { get; set; }

    [Required]
    [StringLength(FieldLimits.NameMaxLength)]
    [NoControlCharacters]
    [Display(Name = "Title")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Console")]
    public int? ConsoleId { get; set; }

    [Range(1, FieldLimits.CopiesMax)]
    [Display(Name = "Copies")]
    public int Copies { get; set; } = 1;

    [Display(Name = "On wishlist")]
    [SuppressMessage("Major Bug", "S6964", Justification = "A checkbox: not posted means not checked.")]
    public bool IsOnWishlist { get; set; }

    [BindNever]
    [ValidateNever]
    public IReadOnlyList<SelectListItem> ConsoleOptions { get; set; } = [];

    /// <summary>The current cover while editing; null without one.</summary>
    [BindNever]
    [ValidateNever]
    public CoverInfo? Cover { get; set; }
}
