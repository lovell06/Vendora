namespace Vendora.Web.Features.Admin.Products.Shared;

/// <summary>A photo chosen on this device, kept in memory until it is uploaded.</summary>
public sealed class ProductPhoto
{
    public required string FileName { get; init; }
    public required string ContentType { get; init; }
    public required byte[] Data { get; init; }

    /// <summary>A small version as a data URL.</summary>
    public required string Preview { get; init; }
}

/// <summary>What ProductPhotoGrid shows for one photo, whether it is on the server or still on this device.</summary>
/// <param name="Key">Identifies the photo while the order changes.</param>
public sealed record PhotoTile(object Key, string Url);
