# Products

Two pages: the product list at `/products` and the product detail page at `/products/{Id}`.

## Product list

`/products?category={id}&q={text}` reads both filters from the address, so a list can be shared, reloaded, and left with Back. [ProductsLink](../../Components/UI/Navigation/ProductsLink.cs) builds these addresses.

- `GET /api/products` returns 24 products per page, filtered by the server; "Show … more" loads the next page.
- The search box in the header opens this page. It searches in the product name, ignores case, but does not ignore Vietnamese accents.
- Each category has its own shape and colors ([CategoryStyle](../../Components/UI/Shapes/CategoryStyle.cs)), chosen from its ID.
- An unknown category shows a not-found message, an empty result offers to clear the filters, and a failure offers a retry.
- [ProductCards.razor](ProductCards.razor) adds products to the cart. Guests go to `/login` first. A product with exactly one option is added directly; with several options, [VariantPickerDialog.razor](VariantPickerDialog.razor) asks which one.

## Product detail

The page at `/products/{Id}` (numeric Catalog product id) loads `GET /api/products/{id}` through the Gateway: name, brand, category, description, images, and variants with price and availability.

### Try it

Start the backend, follow the [Web instructions](../../README.md#run-and-explore), open a product from the homepage (for example `http://localhost:5111/products/1`).

### Current behavior

| Action or state | Result |
| --- | --- |
| Open a product | Loads from the API; shows a skeleton, then details. A product that is unknown, hidden, or deleted shows "Product not found"; other failures offer a retry |
| Variants | Every variant can be looked at; the first one in stock is preselected. Photo, price, stock, and product code (SKU) follow the selected variant |
| Stock | "In stock", "Almost gone, {n} left" from 3 down ([StockLevel](../../Gateway/StockLevel.cs)), or "Out of stock". The button is locked for a variant without stock and for a discontinued product, which stays visible |
| Images | All photos of the product; choosing a variant moves to its own photo |
| Add to cart | Guests are sent to `/login?returnUrl=…` and come back to the product. Signed-in customers send `POST /api/carts/add-item`; the photo flies into the cart icon and a snackbar offers "View cart". Refusals of the backend are shown, and the page loads the product again when it is no longer for sale. A new account whose cart is not ready yet is asked to try again |
| Related products | Up to four other products of the same category from `GET /api/products?categoryId=…` |
| Change product route | Reloads data and resets quantity, variant, and gallery state |

The quantity is limited to 1–99 and to the stock shown; the backend decides what is really available.

[ProductDetails.razor](ProductDetails.razor) coordinates loading, selection, and the cart. [ProductGallery.razor](ProductGallery.razor) shows the photos, and [VariantOptions.razor](VariantOptions.razor) the variants, on this page and in the picker.

## Backend changes made for this screen

- `GET /api/products/{id}`: 404 for a hidden or deleted product, and removed variants are left out; each variant now includes `id`, `inStock`, and `availableQuantity`; Catalog asks Inventory about all variants in one call (`POST /internal/availability`). A variant without an inventory record is treated as out of stock.
- `GET /api/products`: new optional `search` parameter (name contains, case-insensitive).

## Verification when making changes

Build using the [Web instructions](../../README.md#verification-when-making-changes). Manually check variant changes, the gallery, out-of-stock variants, a product that is discontinued while its page is open, adding as guest vs signed in, the variant picker, route changes, unknown ids, and a stopped Gateway or Inventory service.

[Home](../Home/README.md) · [Web](../../README.md).
