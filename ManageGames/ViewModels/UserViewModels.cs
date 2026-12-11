using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using ManageGames.Auth;
using ManageGames.Services;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace ManageGames.ViewModels;

public sealed class UserListViewModel
{
    public IReadOnlyList<UserListItem> Users { get; set; } = [];
    public Guid CurrentUserId { get; set; }
}

public sealed class CreateUserViewModel
{
    [Required]
    [StringLength(FieldLimits.UsernameMaxLength)]
    [NoControlCharacters]
    [Display(Name = "Username")]
    public string Username { get; set; } = string.Empty;

    [Required]
    [StringLength(PasswordPolicy.MaxLength, MinimumLength = PasswordPolicy.MinLength)]
    [DataType(DataType.Password)]
    [Display(Name = "Initial password")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Administrator")]
    [SuppressMessage("Major Bug", "S6964", Justification = "A checkbox: not posted means not checked.")]
    public bool IsAdmin { get; set; }
}

public sealed class ResetPasswordViewModel
{
    [BindNever]
    [ValidateNever]
    public string Username { get; set; } = string.Empty;

    [Required]
    [StringLength(PasswordPolicy.MaxLength, MinimumLength = PasswordPolicy.MinLength)]
    [DataType(DataType.Password)]
    [Display(Name = "Temporary password")]
    public string NewPassword { get; set; } = string.Empty;
}
