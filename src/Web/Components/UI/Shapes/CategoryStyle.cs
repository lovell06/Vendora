namespace Vendora.Web.Components.UI.Shapes;

/// <summary>The shape and colours that mark one category everywhere: on cards, on the home page and on its own page.</summary>
/// <param name="Shape">Shape behind the product.</param>
/// <param name="HoverShape">Shape it turns into on hover.</param>
/// <param name="Tone">Colour of the shape on a neutral card.</param>
/// <param name="Field">Background of the category banner.</param>
/// <param name="FieldTone">Colour of the shape on that background.</param>
public sealed record CategoryStyle(ShapeKind Shape, ShapeKind HoverShape, BrandTone Tone, BrandTone Field, BrandTone FieldTone)
{
    /// <summary>For lists that are not limited to one category.</summary>
    public static readonly CategoryStyle All =
        new(ShapeKind.Sunny, ShapeKind.Cookie, BrandTone.Orange, BrandTone.Blue, BrandTone.Orange);

    private static readonly CategoryStyle[] Styles =
    [
        new(ShapeKind.Cookie, ShapeKind.Sunny, BrandTone.Yellow, BrandTone.Yellow, BrandTone.Orange),
        new(ShapeKind.Square, ShapeKind.Gem, BrandTone.Blue, BrandTone.Blue, BrandTone.Navy),
        new(ShapeKind.Clover, ShapeKind.Puff, BrandTone.Orange, BrandTone.Orange, BrandTone.Yellow),
        new(ShapeKind.Gem, ShapeKind.Cookie, BrandTone.Sky, BrandTone.Sky, BrandTone.Blue),
        new(ShapeKind.Puff, ShapeKind.Flower, BrandTone.Peach, BrandTone.Peach, BrandTone.Orange)
    ];

    // Categories are created by the store, so the style follows the ID: a category keeps its look when others come and go.
    public static CategoryStyle For(int categoryId) => Styles[(int)((uint)(categoryId - 1) % (uint)Styles.Length)];
}
