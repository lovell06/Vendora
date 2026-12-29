# Orders

Checkout and a customer's own orders. All data comes from the [Ordering API](../../../../README.md#order-lifecycle) through [GatewayClient](../../Gateway/GatewayClient.cs). Only the `Customer` role can open these pages.

## Try it

Start the backend, run Web using the [shared setup instructions](../../README.md#run-and-explore), sign in as a customer, add a product to the cart, and press "Check out".

## Current behavior

| Route | Behavior |
| --- | --- |
| `/checkout?items=1&items=2` | The chosen variant ids are in the address, so reloading keeps them. Without any, the page goes to `/cart`. An address can be added on the page itself |
| `/orders/{id}/success` | Reads the order from the API; opening the address proves nothing. While the order is `Pending` it asks again every 5 seconds. An order that is already being prepared opens its details instead |
| `/orders?status=…&page=…` | Four filters with their counts, 10 orders on a page. Every status belongs to exactly one filter ([OrderFilter.cs](OrderFilter.cs)) |
| `/orders/{id}` | Progress, items, address, carrier, and amounts. The cancel button follows `canCancel` from the API |

Cash on delivery is the only way to pay. VNPAY is not shown until the backend supports it.

### Placing an order once

[OrderPlacement](../../Gateway/OrderPlacement.cs) makes one `Idempotency-Key` when the page opens.

- **No answer** (a lost connection, or a 5xx that does not come from Ordering itself): the order may exist. The same key is sent again after 2 and 4 seconds. If there is still no answer, the form stays locked and "Try again" sends the same key once more, so the server returns the order it already has.
- **A refusal**: there is no order, or it is rejected. The next attempt gets a new key.

The button is locked while a request is on its way. When the customer leaves the page meanwhile, a message with a link reports the order.

| Refusal | What the customer sees |
| --- | --- |
| `placing_order.price_changed` | A dialog with the old and the new amounts; ordering continues only after "Order at the new price" |
| `inventory_item.insufficient_available_stock` | "Not enough stock" with the way back to the cart |
| `placing_order.item_unavailable`, `placing_order.product_not_found` | "An item is no longer for sale" with the way back to the cart |
| `getting_selected_item.product_not_found_in_cart` | "These items are not in your cart", with a link to the orders in case they were just ordered |
| `placing_order.shipping_address_not_found` | The addresses are loaded again and the customer chooses another one |
| `placing_order.service_unavailable` | Nothing was ordered; try again later |

### Cancelling

The dialog asks for a reason and sends it as the customer read it. "Another reason" sends none. After the answer the order is always read again: when staff started on it in the meantime, the page shows the new status and says that it was not cancelled.

## Source layout

| File | Responsibility |
| --- | --- |
| [CheckoutPage.razor](CheckoutPage.razor) | The form, the quote, and every refusal above |
| [OrderPlacedPage.razor](OrderPlacedPage.razor) | The page after ordering |
| [OrdersPage.razor](OrdersPage.razor), [OrderDetailsPage.razor](OrderDetailsPage.razor), [CancelOrderDialog.razor](CancelOrderDialog.razor) | The list, one order, and cancelling |
| [OrderStep.cs](OrderStep.cs), [OrderSteps.razor](OrderSteps.razor) | The steps of an order, also for orders that ended early |
| [OrderStatusView.cs](OrderStatusView.cs) | Name, icon and color of each status, and the text for reason codes |
| [OrderItems.razor](OrderItems.razor), [OrderTotals.razor](OrderTotals.razor) | Items and amounts; the cart uses the amounts too |
| [ProductLooks.cs](ProductLooks.cs) | Orders have no photos, so each product is loaded once per circuit. A product that is gone shows an icon |
| [OrderLink.cs](OrderLink.cs) | Order numbers (`VD-1048`) and links |

## Verification when making changes

Run the [unit tests](../../README.md#verification-when-making-changes). Then check by hand: two quick clicks on "Place order"; a price changed while the page is open; the Gateway stopped while ordering, then started again; the last item bought by someone else; cancelling an order that staff have just started on; and phones, where the total and the button stay at the bottom.

[Account](../Account/README.md) · [Products](../Products/README.md) · [Web](../../README.md).
