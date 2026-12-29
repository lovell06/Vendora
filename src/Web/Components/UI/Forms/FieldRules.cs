using Vendora.Web.Gateway;
using Vendora.Web.Localization;

namespace Vendora.Web.Components.UI.Forms;

/// <summary>
/// Rules for the Validation parameter of MudBlazor fields: they return the message to show, or null when the value is fine.
/// Do not use the Error parameter for this, because the field clears it whenever its value changes.
/// </summary>
public static class FieldRules
{
    public static Func<string?, string?> Required(string message) => value => string.IsNullOrWhiteSpace(value) ? message : null;

    /// <summary>Accepts spaces between the digits. Send <see cref="PhoneFormatter.Parse"/> of the text to the API.</summary>
    public static readonly Func<string?, string?> PhoneNumber = value =>
        string.IsNullOrWhiteSpace(value) ? Text.Get("Enter your phone number.")
        : PhoneFormatter.Parse(value) is null ? Text.Get("Enter 9 to 15 digits.")
        : null;
}
