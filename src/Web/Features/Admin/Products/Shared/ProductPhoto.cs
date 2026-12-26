using Vendora.Web.Gateway.Admin;

namespace Vendora.Web.Features.Admin.Products.Shared;

/// <summary>A photo chosen on this device, kept in memory until it is uploaded.</summary>
public sealed class ProductPhoto
{
    public required string FileName { get; init; }
    public required string ContentType { get; init; }
    public required byte[] Data { get; init; }
    public required string Preview { get; init; }
    public byte[]? Cutout { get; set; }
    public bool UseCutout { get; set; }

    public ProductImageFile ToFile() => new(FileName, ContentType, () => new MemoryStream(Data), Cutout, UseCutout);
}

public enum CutoutStatus { None, Removing, Failed, Ready }

/// <summary>Key identifies a draft or saved photo while the order changes.</summary>
public sealed record PhotoTile(object Key, string Url, bool IsCutout, bool CanChoose, CutoutStatus Status);
