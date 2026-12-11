using System.ComponentModel.DataAnnotations;
using ManageGames.Helpers;

namespace ManageGames.ViewModels;

/// <summary>
/// Rejects names with tabs, line breaks or other control characters (see <see cref="ControlCharacters"/>).
/// Text boxes drop line breaks, so these only arrive with a pasted tab or a crafted request; kept out of the
/// names, they can't break up the lists or the log lines that show them.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class NoControlCharactersAttribute() : ValidationAttribute("The {0} field can't contain tabs, line breaks or other control characters.")
{
    public override bool IsValid(object? value)
    {
        return value is not string text || !ControlCharacters.AnyIn(text);
    }
}
