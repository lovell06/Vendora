namespace Vendora.Web.Components.UI.Forms;

/// <summary>
/// Rules for the Validation parameter of MudBlazor fields: they return the message to show, or null when the value is fine.
/// Do not use the Error parameter for this, because the field clears it whenever its value changes.
/// </summary>
public static class FieldRules
{
    public static Func<string?, string?> Required(string message) => value => string.IsNullOrWhiteSpace(value) ? message : null;
}
