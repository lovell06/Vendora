# Home

The storefront homepage at `/` and `/home`. It shows what is new and leads to the product list. All data comes from the API Gateway through [GatewayClient](../../Gateway/GatewayClient.cs).

## Try it

Start the backend, run Web using the [shared setup instructions](../../README.md#run-and-explore), then open `http://localhost:5111/`.

## Current behavior

- The page loads `GET /api/categories` and the 24 newest products (`GET /api/products`) and fills every block from them, so nothing on the page is fictional.
- The hero shows up to three products that are in stock, from different categories where possible. On wide screens one panel is open and the others open on click; on phones the panels scroll sideways.
- "What are you looking for?" shows up to ten categories. The picture is the newest product of the category among the 24 loaded; without one, the shape shows an icon.
- "New arrivals" shows up to nine products, the first one large. "See all" opens [`/products`](../Products/README.md).
- Two more products get a colored block when enough products are in stock.
- The last row shows the hotline, opening hours, and email from the `Store` section of the configuration.
- Prices show "From …" when the options of a product have different prices. Products without stock show "Out of stock" instead of the cart button.
- `/?panel=cart` still opens the cart panel for signed-in customers.
- Failures show the backend message with a retry action. A store without products shows a message.

## Source layout

| File | Responsibility |
| --- | --- |
| [Home.razor](Home.razor) | Loads the data and lays out the blocks |
| [HomeHero.razor](HomeHero.razor) | The panels at the top |
| [HomeLayout.razor](HomeLayout.razor) | Layout still used by the product detail and cart pages, until they move to `MainLayout` |

The add-to-cart behavior is in [ProductCards.razor](../Products/ProductCards.razor), shared with the product list.

## Verification when making changes

Build using the [Web instructions](../../README.md#verification-when-making-changes). Manually check an empty store, a stopped Gateway, products without a picture, themes, and widths of 390, 860, and 1440 px.

[Products](../Products/README.md) · [Authentication](../Authentication/README.md) · [Web](../../README.md).
