# Imaging

Cuts products out of their photos. Catalog calls it when an admin wants an image without its background. It has no database and no queue, and it keeps no files.

[Back to the project overview](../../../README.md)

## API

`POST /internal/images/cutout`, for other services only: the Gateway has no route to it. The request body is the image file itself.

| Response | Meaning |
| --- | --- |
| `200` `image/webp` | The product alone, in the middle of a transparent square, with a margin of 2% |
| `204` | At least 5% of the image is fully transparent already, so there is nothing to remove |
| `400` `product_image.unreadable` | Not an image, damaged, or larger than 50 megapixels |
| `400` `product_image.no_subject` | No product was found |
| `503` | One image is being processed and ten are waiting |

Admins use `POST /api/products/images/cutout` of Catalog, a form with one file in the field `image`. It gives the same answers and stores nothing.

`POST /api/products/{id}/images/{imageId}/cutout` does the same for an image that a product already has. It stores the result next to the original, and `PUT /api/products/{id}/images/{imageId}/display` with `{ "useCutout": true }` makes the store show it.

When Imaging is off, fails or takes longer than 20 seconds, Catalog answers `503` `product_image.cutout_unavailable`, and everything else keeps working.

## Model

IS-Net for general use (`isnet-general-use.onnx`, 179 MB, Apache License 2.0), from the [rembg](https://github.com/danielgatis/rembg) project. The file is not in Git; the Dockerfile downloads it and checks its hash.

It works well when the product stands out from its background. Expect poor results when both have the same color (white earphones on white paper, a black mouse on black cloth), when the photo shows only a part of the product, or when the product is out of focus.

## Run from source

Download the model once, from the repository root:

```sh
mkdir -p src/Services/Imaging/Api/models
curl -L -o src/Services/Imaging/Api/models/isnet-general-use.onnx \
  https://github.com/danielgatis/rembg/releases/download/v0.0.0/isnet-general-use.onnx
dotnet run --project src/Services/Imaging/Api --launch-profile http
```

`Imaging:ModelPath` changes where the file is read from. Try it with a photo:

```sh
curl --data-binary @photo.jpg -o cutout.webp http://localhost:5270/internal/images/cutout
```

A Catalog API that also runs from source needs `Services__Imaging__BaseAddress=http://localhost:5270/`.

The tests use a stand-in for the model. One test uses the real file and runs only when you ask for it:

```sh
dotnet run --project tests/Vendora.UnitTests -- -explicit only
```

## Memory and speed

A photo of 12 megapixels takes about 3 seconds on two cores. At rest the container uses about 0.5 GB; the most it used in tests was 1.3 GB for such photos and 1.4 GB for one of 50 megapixels. Compose limits it to 2 GB.
