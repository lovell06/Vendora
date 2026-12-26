namespace Vendora.Web.Components.UI.Shapes;

/// <summary>
/// Brand colours for large areas. app.css turns each one into <c>tone-{name}</c> (a shape) and <c>field-{name}</c> (a background).
/// </summary>
public enum BrandTone { Blue, Orange, Yellow, Sky, Peach, Navy }

public static class BrandToneExtensions
{
    public static string ToneClass(this BrandTone tone) => $"tone-{tone.ToString().ToLowerInvariant()}";
    public static string FieldClass(this BrandTone tone) => $"field-{tone.ToString().ToLowerInvariant()}";
}
