using System.ComponentModel.DataAnnotations;
using ManageGames.Models;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ManageGames.ViewModels;

public sealed class ConsoleListViewModel
{
    public IReadOnlyList<GameConsole> Consoles { get; set; } = [];
    public string? Search { get; set; }
}

/// <summary>Add and edit form of a console; <see cref="Id"/> is null while adding.</summary>
public sealed class ConsoleFormViewModel
{
    public int? Id { get; set; }

    [Required]
    [StringLength(FieldLimits.NameMaxLength)]
    [NoControlCharacters]
    [Display(Name = "Name")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Company")]
    public int? CompanyId { get; set; }

    [BindNever]
    [ValidateNever]
    public IReadOnlyList<SelectListItem> CompanyOptions { get; set; } = [];
}
