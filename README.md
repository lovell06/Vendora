# Vendora

Vendora is an e-commerce project for developers building commerce services and a storefront. It uses **.NET 10**, separates business capabilities into five microservices, exposes APIs through a Gateway, and provides a **Blazor Interactive Server** frontend.

> **Under development:** The Web frontend calls the backend through the API Gateway (catalog, categories, availability, sign-in/registration, cart, account, admin catalog); there is no mock data. The ordering workflow has no Web screens yet.

## Getting started

1. Start the backend with the [Docker Compose guide](composes/README.md): prepare environment files, secrets, and RSA keys, validate the configuration, start the stack, and open Scalar.
2. Install the **.NET SDK 10**, then run Web from the repository root (Web runs separately from Compose):

```sh
dotnet restore src/Web/Vendora.Web.csproj
dotnet run --project src/Web/Vendora.Web.csproj --launch-profile http
```

Open [http://localhost:5111](http://localhost:5111). Web reads all data from the backend through the Gateway, so the catalog is empty until you create categories and products (for example as an admin under `/admin`).

> **Upgrading from a checkout before 2026-12-06:** every service's EF Core migrations were squashed into a single `Initialize` migration, and RabbitMQ queues are now quorum queues. Existing databases and queues are incompatible. Run `docker compose down -v` before starting the new version; this deletes all local data.

## Components and current capabilities

| Component | Scope in the codebase |
| --- | --- |
| Identity | Registration, login, logout, email verification, and employee account creation |
| Catalog | Products, variants, categories, product lifecycle states, and product/variant images stored in Azure Blob Storage (Azurite locally) |
| Inventory | Stock queries, adjustments, availability checks, and reservations (reservations require an authenticated user) |
| Cart | Adding, removing, updating quantities, and querying cart items |
| Ordering | Placing, canceling, preparing, delivering, and completing orders |
| API Gateway | HTTP routing through YARP and aggregated API documentation in Development |
| Web | Catalog browsing/search through the Gateway, product details with variants and stock, cart, and sign-in/registration |

The backend uses ASP.NET Core Minimal APIs, Entity Framework Core 10, and PostgreSQL 18. Redis supports Identity; RabbitMQ carries events between services; Catalog stores product images in Azure Blob Storage, emulated locally by Azurite. `InventoryItem` and `Order` use PostgreSQL `xmin` as an optimistic concurrency token. API authentication uses JSON Web Tokens (JWTs) signed with RSA keys. Web uses MudBlazor and locally hosted Inter fonts, supports light/dark/system themes, and displays its interface in English.

## Architecture

Each service contains `Api`, `Application`, `Domain`, `Infrastructure`, and `Worker` projects. Api handles HTTP, Application coordinates use cases, Domain holds business rules, and Infrastructure handles persistence and external integrations. Workers publish outbox events and process inbox events received from RabbitMQ.

Each use case lives in one file in `Application` as a static class with nested `Command` or `Query`, `Handler`, `Response`, and related types; the matching Api folder holds the endpoint and its request class (for example `GetProductEndpoint` and `GetProductRequest`).

Events between services use a transactional outbox and a transactional inbox, both shared from `BuildingBlocks/Messaging.EfCore`:

- **Outbox:** a use case adds an integration event through `IIntegrationEventOutbox`; the event is stored in `outbox_messages` in the same transaction as the business data. `OutboxMessagePublisher` in the service's Worker publishes it to the `vendora.events` topic exchange, using the event's routing key (from `Vendora.Contracts.Messaging.RoutingKeys`) and the outbox row id as the message id. Failed publishes are retried with backoff (`Outbox:RetryDelays`).
- **Inbox:** `RabbitMqMessageConsumer` only writes each delivery to `inbox_messages` (duplicates by message id are ignored) and then acknowledges it. `InboxMessageProcessor` takes one due message at a time with `FOR UPDATE SKIP LOCKED`, runs its handler in a new DI scope and database transaction, and marks it processed in the same transaction. On failure it rolls back, records `last_error`, schedules a retry (`Inbox:RetryDelays`), and sets `dead_at` after `Inbox:MaxAttempts` (default 10).
- Each consuming worker declares its own quorum queue (`Vendora.Contracts.Messaging.QueueNames`) and binds only the routing keys it has handlers for.

Delivery is at-least-once: a handler can run again after a crash, so handlers should be idempotent. Services also call each other directly over HTTP; for example, Ordering has clients for Cart, Catalog, and Inventory.

```mermaid
flowchart LR
    Client["HTTP client"] --> Gateway["API Gateway / YARP"]
    Web["Blazor Web"] -.->|Catalog, authentication, cart| Gateway

    subgraph APIs["Business APIs"]
        Identity["Identity"]
        Catalog["Catalog"]
        Inventory["Inventory"]
        Cart["Cart"]
        Ordering["Ordering"]
    end

    Gateway --> Identity
    Gateway --> Catalog
    Gateway --> Inventory
    Gateway --> Cart
    Gateway --> Ordering

    Identity --> Postgres[("PostgreSQL")]
    Catalog --> Postgres
    Inventory --> Postgres
    Cart --> Postgres
    Ordering --> Postgres
    Identity --> Redis[("Redis")]
    Catalog --> Blob[("Azure Blob / Azurite")]

    Postgres -->|Read outbox_messages| Publishers["Publishing workers"]
    Publishers --> RabbitMQ["RabbitMQ (vendora.events)"]
    RabbitMQ --> Consumers["Consuming workers"]
    Consumers -->|Write inbox_messages, then process| Postgres
```

This diagram summarizes groups of connections. Web reaches every service only through the Gateway.

```text
Vendora.slnx             # .NET solution
compose.yaml            # Combined backend configuration
composes/               # Infrastructure, APIs, workers, local env files and secrets
src/
  ApiGateway/           # YARP and API documentation
  BuildingBlocks/       # Shared CQRS, results, messaging core, Messaging.RabbitMq, Messaging.EfCore
  Contracts/            # Exchange, queue, and routing-key names shared by services
  Services/             # Identity, Catalog, Inventory, Cart, Ordering
  Web/                  # Blazor, features, UI components, and static assets
```

`BuildingBlocks/Cqrs` provides Command Query Responsibility Segregation (CQRS) infrastructure, separating requests that change data from queries. `BuildingBlocks/Messaging` holds the transport-independent abstractions (outbox, publisher, inbox writer, event type registry, dispatcher); `Messaging.RabbitMq` and `Messaging.EfCore` implement them. Each service registers its layers with `AddApplicationLayer`, `AddInfrastructureLayer`, `AddApiLayer`, and `AddWorkerLayer`. The `tests/` directory is currently empty.

## Project status

Last updated 2026-12-06, against branch `refactor/transactional-messaging` (commit `9e0e04e`, not yet merged into `main`).

**Recently completed**

- Messaging: RabbitMQ and EF Core code split out of the messaging core; all services use the shared outbox (`IIntegrationEventOutbox`), and Cart, Inventory, and Identity consume events through the transactional inbox with retry backoff and dead-lettering. The old per-service outbox workers and `IEventBus` were removed. Routing keys now come from `Vendora.Contracts` (for example `identity.customer-registered`, `catalog.product-variant-added`, `ordering.order-placed`, `ordering.order-cancelled`).
- Inventory: `ReleaseStock` no longer retries concurrency conflicts itself; the inbox processor retries the whole message in a fresh transaction.
- Ordering: the unique index on `order_items.sku` was removed, so the same SKU can appear in many orders; outbox payloads are stored as `text`.
- Migrations: squashed into one `Initialize` migration per service (see the upgrade note in Getting started).
- Cart: adding an item that is already in the cart increases its quantity by the requested amount only.
- Error handling: all five APIs and the API Gateway return errors as `application/problem+json` (RFC 9457) with `code` and `traceId`. `Error` is only passed between layers inside a service; the mapping both ways is in `src/BuildingBlocks/Http`.
- Catalog: product creation validates image count, content type, size, and variant image indexes before uploading anything; product details request availability per variant; the product list no longer fails for products without a primary image.
- API Gateway: validates JWTs and rejects access tokens revoked at logout.

**Known gaps (not yet fixed)**

| Area | Gap |
| --- | --- |
| Inventory reservation | Any authenticated user can call `/api/inventory-items/reserve` through the Gateway; there is no service-to-service policy |
| Placing orders | Stock is reserved over HTTP inside the Ordering database transaction, with no compensation or idempotency key; a timeout after a successful reserve leaves stock reserved |
| Stock commit | `InventoryItem.Commit` is never called: completing an order does not reduce on-hand stock, and reserved quantity only grows |
| Outbox cleanup | `OutboxMessageCleaner` deletes messages that were **not** published after the retention period and keeps published ones; both cleaners compute their cutoff once at startup |
| Event delivery | Queues and bindings are declared only by consuming workers and the publisher uses `mandatory: false`, so events published before the consumer's first start are dropped |
| Authentication | No refresh-token endpoint (sessions end when the 60-minute access token expires); login checks email verification before the password; 401/403 responses have empty bodies except in Catalog |
| Media route | The Gateway `/media` route hard-codes the dev account name `catalogdevaccount` and exists only in `appsettings.Development.json` |
| Tests | There are no automated tests |

## Development and verification

Building on the host requires the .NET SDK 10. Run from the repository root:

```sh
dotnet restore Vendora.slnx
dotnet build Vendora.slnx --no-restore
```

The repository has no automated test projects yet. A build verifies compilation; API and cross-service workflows still need testing with workers running. Component READMEs describe suggested manual checks.

Documented behavior was checked against the source code on 2026-12-06. Restore, builds, applications, containers, and browser checks were not run during this documentation update.

## Component documentation

| Guide | Contents |
| --- | --- |
| [Backend and Docker Compose](composes/README.md) | Prerequisites, environment files/secrets, migrations, API addresses, and troubleshooting |
| [Web](src/Web/README.md) | Running Blazor, routes, frontend structure, and integration limits |
| [Home](src/Web/Features/Home/README.md) | Catalog listing, search, categories, and cart panel |
| [Products](src/Web/Features/Products/README.md) | Details, variants, stock, images, and add to cart |
| [Authentication](src/Web/Features/Authentication/README.md) | Sign-in/registration, session, and Gateway configuration |
| [Shared UI](src/Web/Components/UI/README.md) | Components, usage examples, themes, and integration conventions |

## License

The repository does not contain a project-wide license file. The Inter font license is provided separately in [LICENSE.txt](src/Web/wwwroot/fonts/inter/LICENSE.txt) and applies to the font.
