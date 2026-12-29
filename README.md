<h1>
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/banner-dark.svg">
  <img src="docs/images/banner-light.svg" width="880" alt="Vendora: an online store and the services behind it, on .NET 10 with Blazor, PostgreSQL, Redis, RabbitMQ and Azure Blob Storage.">
</picture>
</h1>

Vendora is an e-commerce project for developers building commerce services and a storefront. Customers browse the catalog, manage a cart, and sign in through a Blazor frontend; admins manage products and categories. The backend is split into five services that you reach through one API Gateway.

> [!NOTE]
> Vendora is under development. Customers can place, follow and cancel cash-on-delivery orders in Web. Staff still handle orders through the API, and there is no online payment. See [Known gaps](#known-gaps).

[Quick start](#quick-start) · [Architecture](#architecture) · [Events](#events-between-services) · [Order lifecycle](#order-lifecycle) · [API](#api) · [Project layout](#project-layout) · [Known gaps](#known-gaps) · [Guides](#guides)

## Quick start

You need Docker with the Compose plugin.

**1. Prepare the local configuration.** Environment files, secrets, and RSA keys are not in Git. Create them by following the [Docker Compose guide](composes/README.md#1-prepare-local-configuration). The Gateway also needs two files that the guide does not list yet:

| File under `composes/` | Contents |
| --- | --- |
| `apigateway/environments/jwt.env` | `Jwt__Issuer`, `Jwt__Audience`, `Jwt__PublicKeyPath=/run/secrets/jwt_public_key` |
| `apigateway/environments/redis.env` | `ConnectionStrings__Redis=redis:6379` |

**2. Start the backend and Web** from the repository root:

```sh
docker compose config --quiet
docker compose up --build -d
docker compose ps
```

Web starts last, after the Gateway is healthy. To run it with the .NET SDK instead, for example while editing the UI, see the [Web guide](src/Web/README.md#run-and-explore).

| Open | Address |
| --- | --- |
| Storefront | http://localhost:5111 |
| Admin | http://localhost:5111/admin |
| API reference (Scalar, Development only) | http://localhost:8080/scalar |
| Gateway health | http://localhost:8080/health |
| RabbitMQ Management | http://localhost:15672 |

The catalog starts empty. Enable the seeded admin account in `composes/identity/environments/admin.account.env`, sign in, then add categories and products under `/admin`.

> [!WARNING]
> If your local database was created before 2026-12-06, run `docker compose down -v` first. Migrations were squashed and the queues changed type, so old data is incompatible. This command deletes all local data.

## Architecture

<p>
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/architecture-dark.svg">
  <img src="docs/images/architecture-light.svg" width="880" alt="Architecture: Web and other HTTP clients call the API Gateway, which checks the token and routes to Identity, Catalog, Cart, Inventory and Ordering. Over HTTP, Ordering calls Cart, Catalog and Inventory, Cart calls Catalog, and Catalog calls Inventory and Imaging. The Workers of the five routed services exchange events through RabbitMQ. Data is stored in PostgreSQL, Redis and Azure Blob Storage.">
</picture>
</p>

An envelope marks the services that send or handle events. [Imaging](src/Services/Imaging/README.md) has no route in the Gateway: only Catalog calls it, and it is a single `Api` project without a database or events. Each of the other services has five projects:

| Project | Responsibility |
| --- | --- |
| `Api` | HTTP endpoints, authentication, and authorization policies |
| `Application` | Use cases, one file each, with the command or query and its handler nested in one static class |
| `Domain` | Business rules |
| `Infrastructure` | EF Core persistence and clients for other services |
| `Worker` | Publishes events from the outbox and handles events from the inbox |

Access tokens are JWTs signed by Identity with an RSA private key; the Gateway and the other services verify them with the public key.

Identity keeps sign-in data (email, password hash, role, status) in `accounts` and the profile (name, phone number) in `users`. Customers also have an address book in `user_addresses`: at most 10 addresses, one of them the default. A user shares its id with its account, and that id is the token's `sub` claim and the user id stored by the other services.

`Order`, `InventoryItem`, and `StockReservation` use PostgreSQL `xmin` for optimistic concurrency.

Inventory accepts one reservation per order at `POST /internal/reservations`. Repeating the same request holds stock only once. The Worker releases it once on `ordering.order-cancelled` or `ordering.order-rejected`. If a release arrives before the reservation request or the order never held stock, Inventory marks the order as closed and rejects any later reservation request for it.

### Product photos

<p>
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/product-photos-dark.svg">
  <img src="docs/images/product-photos-light.svg" width="880" alt="Product photos: Imaging cuts the product out of a photo, Catalog keeps the original and the cutout, and the admin picks which one the store shows.">
</picture>
</p>

The original file is never replaced, so an admin can switch back at any time. When Imaging is off, products can still be saved with their original photos.

## Events between services

<p>
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/events-dark.svg">
  <img src="docs/images/events-light.svg" width="880" alt="Event map: identity.customer-registered makes Identity email the verification link and Cart create an empty cart. catalog.product-variant-added makes Inventory create the stock record. ordering.order-placed makes Cart remove the ordered items. ordering.order-cancelled makes Inventory release the reserved stock.">
</picture>
</p>

A service never publishes directly from a request. It saves the event next to its business data, and Workers handle delivery:

<p>
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/event-delivery-dark.svg">
  <img src="docs/images/event-delivery-light.svg" width="880" alt="Event delivery, with ordering.order-placed as the example: Ordering saves the order and the event in one transaction, its Worker publishes the event to RabbitMQ, and the Worker of Cart stores it in the inbox, then removes the ordered items in one transaction. Failed steps run again after 5 seconds, 10 seconds, 1 minute, 2 minutes, then every hour. The inbox stops after 10 attempts; the outbox keeps going.">
</picture>
</p>

Both patterns live in [`BuildingBlocks/Messaging.EfCore`](src/BuildingBlocks/Messaging.EfCore). Tune them with the `Outbox` and `Inbox` configuration sections. Routing keys and queue names are in [`Contracts/Messaging`](src/Contracts/Messaging).

> [!IMPORTANT]
> A queue exists only after its Worker has started once, and events published before that are lost. On a fresh broker, let every Worker start before you register users or create products.

## Order lifecycle

<p>
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/order-lifecycle-dark.svg">
  <img src="docs/images/order-lifecycle-light.svg" width="880" alt="Order lifecycle: Pending, Confirmed, Preparing, Delivering, Completed. The customer can cancel an order until it ships. When there is not enough stock, the order is Rejected.">
</picture>
</p>

To place a cash-on-delivery order, send an `Idempotency-Key` header and a body with `productVariantIds`, `shippingAddressId`, `paymentMethod` (`Cod`), `expectedTotal` and an optional `note`. Ordering copies the customer's address from Identity, prices the cart again and returns 409 if the total has changed. It saves a `Pending` order with the customer's email before asking Inventory to reserve stock by order ID.

A successful reservation confirms the order and returns 201 with its location. A failed reservation leaves a `Rejected` order with the reason in its history. Reusing the same key for the same customer returns 200 with the existing order in any status, even after Cart removes the items.

If Ordering stops before it saves the result, the order stays `Pending`. The Ordering Worker rejects such orders two minutes after they were placed, with the reason `placing_order.timed_out`. Set `OrderExpiry:PendingAfter` in its [`appsettings.json`](src/Services/Ordering/Worker/appsettings.json), or `OrderExpiry__PendingAfter` in the environment, to change the time; it cannot be less than 30 seconds. Several Workers can look at the same time: each order is closed once.

Staff are users with the `Admin` or `Employee` role.

| Action | Request | Who | Stock | Event |
| --- | --- | --- | --- | --- |
| Quote | `POST /api/orders/quote` | Customer | Unchanged | None |
| Place, confirmed | `POST /api/orders/place` | Customer | Reserved | `ordering.order-placed`, `ordering.order-confirmed` |
| Place, rejected | `POST /api/orders/place` | Customer | Any reservation released by the Inventory Worker | `ordering.order-rejected` |
| Placing never finished | None, the Ordering Worker looks every minute | System | Any reservation released by the Inventory Worker | `ordering.order-rejected` |
| Prepare, deliver, complete | `POST /api/orders/prepare`, `/deliver`, `/complete` | Staff | Unchanged | None |
| Cancel | `POST /api/orders/cancel` | The customer who placed it, before staff prepare it | Released | `ordering.order-cancelled` |

An order can only move along the arrows above; asking for a step it cannot take, or has already taken, returns 409. Every change adds one line to `order_status_history` with who made it, or no one when the system did. The order also keeps its own subtotal, shipping fee and total. `AwaitingPayment` and `Returned` exist in the code, but nothing sets them yet.

Customers can cancel their own order while it is `AwaitingPayment` or `Confirmed`, with an optional `reason` of up to 512 characters. From `Preparing` on, the request returns 409 `order.cannot_cancel`. If staff change the order at the same moment, only the first change is saved and the other returns 409 `order.concurrency_conflict`. The order and its history keep the reason, and `ordering.order-cancelled` carries it with `CancelledBy` (`Customer`, `Store` or `System`).

Customers read their own orders at `GET /api/orders/list?page&size&status` and `GET /api/orders/{orderId}`. The list starts with the newest order, takes a `size` of up to 100, returns `totalCount`, and accepts `status` more than once. The detail has the items, address, amounts, payment, shipping and status history, and `canCancel` says whether the customer can still cancel. The history leaves out who made each change.

A quote returns the selected cart items at current prices with the subtotal, shipping fee and total. The fee is the same for every address and is waived when the subtotal reaches a threshold. Both amounts are samples until you set your own: `Shipping:FlatFee` (30,000 VND) and `Shipping:FreeThreshold` (500,000 VND) in Ordering's [`appsettings.json`](src/Services/Ordering/Api/appsettings.json), or `Shipping__FlatFee` and `Shipping__FreeThreshold` in the environment. Ordering reads them when it starts, and does not start if one is missing or negative. Quotes and orders include the same shipping fee and reject the selection if any item is no longer for sale.

## API

All requests go through the Gateway at `http://localhost:8080`.

| Route group | Service | What it does | Access |
| --- | --- | --- | --- |
| `/api/auth` | Identity | Register, sign in, verify email, sign out | Public; signing out needs a token |
| `/api/users` | Identity | Read and update your own name and phone number at `/me`; list, add, change and remove your delivery addresses and choose the default one at `/me/addresses`; create employee accounts | `/me` needs a signed-in user, `/me/addresses` a Customer; the rest needs Admin |
| `/api/products` | Catalog | Browse products and variants; create, update, hide, show, discontinue, reactivate, delete, restore; add, change and remove variants; add, reorder and remove images; preview or save an image without its background, and choose which version the store shows | Reading is public, except `/manage`, which also returns hidden and deleted products; `/manage` and changes need Admin |
| `/api/categories` | Catalog | Browse categories; create, update, delete, restore | Reading is public; changes need Admin |
| `/api/carts` | Cart | List, add, update, and remove items | Customer |
| `/api/inventory-items` | Inventory | Check availability, find items by SKU or low stock, adjust stock, and read the adjustment history | Availability is public. The rest needs Admin |
| `/api/orders` | Ordering | Quote, place a COD order, view, cancel, prepare, deliver, complete | Quoting and placing need a Customer, viewing and cancelling a signed-in user; lifecycle steps need staff |
| `/media` | Azurite | Product images, in Development | Public |

Errors use `application/problem+json` (RFC 9457). Use `code` in client logic and `traceId` to find the request in the logs:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.5",
  "title": "Not Found",
  "status": 404,
  "detail": "Order not found.",
  "instance": "/api/orders/cancel",
  "code": "cancelling_order.order_not_found",
  "traceId": "00-..."
}
```

## Project layout

```text
Vendora.slnx            .NET solution
compose.yaml            Backend and Web, assembled from composes/
composes/               Infrastructure, API, Worker, and Web definitions
docs/images/            Diagrams used in this README
src/
  ApiGateway/           YARP routes, token checks, API reference
  BuildingBlocks/
    Cqrs/               Command and query abstractions
    Results/            Result and Error types
    Http/               Error to ProblemDetails mapping, both ways
    Messaging/          Transport-independent messaging abstractions
    Messaging.EfCore/   Outbox and inbox
    Messaging.RabbitMq/ Publisher and consumer
  Contracts/            Exchange, queue, and routing key names
  Services/             Identity, Catalog, Cart, Inventory, Ordering, Imaging
  Web/                  Blazor storefront and admin
tests/
  Vendora.UnitTests/        Domain, handler and Web logic tests, no infrastructure
  Vendora.IntegrationTests/ Tests against a real PostgreSQL
  Vendora.TestSupport/      Shared test helpers
```

To build everything on your machine:

```sh
dotnet restore Vendora.slnx
dotnet build Vendora.slnx --no-restore
```

To run the tests, with Docker running (the integration tests start PostgreSQL in a container):

```sh
dotnet test --solution Vendora.slnx
```

CI builds and tests every pull request and every push to `main`.

## Known gaps

Checked against the source on 2026-12-29.

| Area | Gap |
| --- | --- |
| Orders in the admin area | Web has no screens for staff to see, prepare, deliver or complete orders. They use the API |
| Completing orders | Nothing calls `InventoryItem.Commit`, so completing an order does not reduce on-hand stock and its reservation is never cleared |
| Payment | Only cash on delivery is supported. Staff mark the order paid by completing it |
| Sessions | Sign-in returns a refresh token, but no endpoint accepts it. Sessions end when the access token expires, after 60 minutes by default |
| Gateway routes | All routes are in `appsettings.Development.json`, and `/media` hard-codes the Azurite account `catalogdevaccount` |
| Tests | Order placement tests use PostgreSQL and the Ordering API. They simulate the other four services, so delivery of events between real services remains untested |

## Guides

| Guide | Read it to |
| --- | --- |
| [Docker Compose](composes/README.md) | Configure and run the backend and Web, inspect events, and troubleshoot |
| [Imaging](src/Services/Imaging/README.md) | Remove image backgrounds: the model, its limits, and running it from source |
| [Web](src/Web/README.md) | Run the frontend and learn its routes, themes, and languages |
| [Admin](src/Web/Features/Admin/README.md) | Work on product, category, and stock management |
| [Home](src/Web/Features/Home/README.md) and [Products](src/Web/Features/Products/README.md) | Work on catalog browsing and product details |
| [Orders](src/Web/Features/Orders/README.md) and [Account](src/Web/Features/Account/README.md) | Work on checkout, a customer's orders, the profile and the address book |
| [Authentication](src/Web/Features/Authentication/README.md) | Understand sign-in, registration, and sessions in Web |
| [Shared UI](src/Web/Components/UI/README.md) | Reuse components and follow UI conventions |
| [Brand guidelines](src/Web/docs/brand-guidelines.md) | Apply colors, type, and tone (in Vietnamese) |

## License

This repository has no project-wide license. The bundled Roboto Flex font is under the [SIL Open Font License 1.1](src/Web/wwwroot/fonts/roboto-flex/LICENSE.txt). The model that removes image backgrounds, downloaded by the Imaging Dockerfile, is under the Apache License 2.0. The icons of the interface and the diagrams come from [Material Symbols](https://github.com/google/material-design-icons), under the Apache License 2.0. The diagrams embed subsets of the same Roboto Flex. The coffee photo is a [sample image of scikit-image](https://scikit-image.org/docs/stable/api/skimage.data.html#skimage.data.coffee), released under CC0.
