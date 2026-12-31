# Docker Compose

A guide for developers running Vendora locally. The stack includes PostgreSQL, Redis, RabbitMQ, Azurite (Azure Blob Storage emulator for product images), five APIs, five workers, Imaging, the API Gateway, and Web.

[Back to the project overview](../README.md). Commands below use a POSIX shell such as Bash/Zsh and run from the **repository root**, not from `composes/`.

## Prerequisites

- A running Docker Engine or Docker Desktop.
- The `docker compose` plugin with `include` support and Docker BuildKit with support for the `COPY --parents` instructions used by the Dockerfiles.
- Available ports `5111`, `8080`, `5432`, `6379`, `5672`, `15672`, and `10000`.
- .NET SDK 10 if you build or run source code outside containers; Dockerfiles supply the SDK for container builds.

## 1. Prepare local configuration

The `environments/` and `secrets/` directories are ignored by Git. A fresh clone needs the files referenced by [compose.yaml](../compose.yaml) and its included files. The repository does not yet provide `.env.example` files; the table below lists required files and configuration keys without real credentials.

For .NET configuration, `__` in an environment variable corresponds to `:` in a configuration key.

Choose PostgreSQL and RabbitMQ credentials, then use matching values in the corresponding application settings. Obtain SMTP credentials from your mail server/provider; the SMTP client currently enables SSL. Replace placeholders with real connection settings before use.

| File under `composes/` | Required contents |
| --- | --- |
| `infra/environments/postgres.env` | `POSTGRES_USER`, `POSTGRES_DB`, `POSTGRES_PASSWORD_FILE=/run/secrets/postgres_password` |
| `infra/secrets/postgres-password.txt` | PostgreSQL password matching the connection strings |
| `infra/environments/object-storage.env` | `AZURITE_ACCOUNTS=<account_name>:<base64_key>`; the account must match the Catalog connection string |
| `infra/environments/rabbitmq.env` | `RABBITMQ_DEFAULT_USER`, `RABBITMQ_DEFAULT_PASS`; use a dedicated application account |
| `shared/environments/aspnetcore.env` | `ASPNETCORE_ENVIRONMENT=Development` for the existing local Gateway routes, OpenAPI, and migrations |
| `shared/environments/netcore.env` | `DOTNET_ENVIRONMENT=Development` for workers |
| `shared/environments/rabbitmq.env` | `RabbitMq__Host=rabbitmq`, `RabbitMq__Port=5672`, `RabbitMq__VirtualHost=/`, `RabbitMq__UserName`, `RabbitMq__Password`. The exchange name is set in code (`vendora.events`) |
| `shared/secrets/jwt-private-key.pem` | RSA private key for Identity |
| `shared/secrets/jwt-public-key.pem` | Matching RSA public key for the other APIs |
| `<service>/secrets/connection-string.txt` | PostgreSQL connection string for each service: `identity`, `catalog`, `inventory`, `cart`, `ordering` |
| `identity/environments/jwt.env` | `Jwt__Issuer`, `Jwt__Audience`, `Jwt__ExpireMinutes`, `Jwt__PrivateKeyPath=/run/secrets/jwt_private_key` |
| `<service>/environments/jwt.env` for the other four services | `Jwt__Issuer`, `Jwt__Audience`, `Jwt__PublicKeyPath=/run/secrets/jwt_public_key`; issuer/audience must match Identity |
| `identity/environments/caching.env` | `ConnectionStrings__Redis=redis:6379` |
| `identity/environments/admin.account.env` | `AdminSeedingEnable`; when enabled, supply `AdminAccount__Email`, `AdminAccount__Password`, `AdminAccount__FullName`, `AdminAccount__PhoneNumber` (9 to 15 digits, may start with `+`) |
| `identity/environments/smtp.env` | `Smtp__Host`, `Smtp__Port`, `Smtp__UserName`, `Smtp__Password`, `Smtp__DisplayName` for verification emails |
| `identity/environments/rabbitmq.consumer.env`, `cart/environments/rabbitmq.consumer.env`, `inventory/environments/rabbitmq.consumer.env` | `RabbitMqConsumer__PrefetchCount` (optional, default 1). The queue name is set in code; a `RabbitMqConsumer__QueueName` value here is overridden |
| `catalog/environments/azureblob.env` | Loaded by Catalog API only: `ConnectionStrings__AzureBlobStorage` pointing at Azurite, for example `DefaultEndpointsProtocol=http;AccountName=<account_name>;AccountKey=<base64_key>;BlobEndpoint=http://object-storage:10000/<account_name>;` |
| `catalog/environments/services.env` | `Services__Inventory__BaseAddress=http://inventory-api:8080/` |
| `cart/environments/services.env` | `Services__Catalog__BaseAddress=http://catalog-api:8080/` |
| `ordering/environments/services.env` | `Services__Cart__BaseAddress=http://cart-api:8080/`, `Services__Catalog__BaseAddress=http://catalog-api:8080/`, `Services__Inventory__BaseAddress=http://inventory-api:8080/`. Optional: `Shipping__FlatFee` and `Shipping__FreeThreshold` in VND, in place of the sample 30000 and 500000. [ordering/api.yaml](ordering/api.yaml) already sets the address of Identity |

Exchange, queue names, and routing keys live in `src/Contracts/Messaging`. Each consuming worker declares a durable **quorum** queue and binds it to the `vendora.events` topic exchange for every event type it has a handler for, so no binding-key configuration is needed. The `rabbitmq.consumer.keys.env` files used before 2026-12-06 are no longer loaded and can be deleted.

| Worker | Queue | Routing keys bound |
| --- | --- | --- |
| Identity | `identity.events` | `identity.customer-registered` |
| Cart | `cart.events` | `identity.customer-registered`, `ordering.order-placed` |
| Inventory | `inventory.events` | `catalog.product-variant-added`, `ordering.order-cancelled` |

Catalog, Identity, and Ordering workers publish from their outbox. Outbox and inbox behavior can be tuned with the `Outbox` and `Inbox` configuration sections (`RetryDelays`, `PublishPollInterval`/`ProcessPollInterval`, `MaxAttempts`, `Retention`); the defaults are suitable for local development.

**Start order matters on a fresh broker:** queues exist only after the consuming worker has started once, and events published to the exchange before that are dropped. After `docker compose down -v`, let all workers start before creating products or registering users.

**Worker configuration gap:** two workers register HTTP clients, but Compose does not load their corresponding service-address files:

| Worker | File not loaded | Keys needed when using the clients |
| --- | --- | --- |
| Cart | `cart/environments/services.env` | `Services__Catalog__BaseAddress` |
| Ordering | `ordering/environments/services.env` | `Services__Cart__BaseAddress`, `Services__Catalog__BaseAddress`, `Services__Inventory__BaseAddress`, `Services__Identity__BaseAddress` |

For workflows using these clients, provide the keys through an environment file already loaded by the worker or adjust its `env_file` configuration. This requires configuration changes beyond starting the existing files; running containers alone does not establish that all business workflows work.

Example container connection string; replace values in `<...>` before use:

```text
Host=postgres;Port=5432;Database=<service_database>;Username=<POSTGRES_USER>;Password=<password>
```

Compose mounts this file as `/run/secrets/ConnectionStrings__Postgres`; applications read it through `AddKeyPerFile`. The hosts `postgres`, `redis`, `rabbitmq`, and `*-api` are Docker network service names. When running applications directly on the host, use host-accessible addresses/ports and local RSA key paths.

PostgreSQL initializes the database named by `POSTGRES_DB`. If you use a separate database per service, ensure those databases exist or that the connection account can create them. APIs **automatically run EF Core migrations at startup only in Development**. In other environments, apply migrations separately before using the APIs. Workers do not migrate; they depend on their API being healthy.

**Migrations were reset on 2026-12-06.** Each service was reduced to a single `Initialize` migration. A database created by an older checkout fails at startup with `relation ... already exists`. Remove the old volumes with `docker compose down -v` (this deletes all local data) before starting.

**Identity gained a second migration on 2026-12-24.** `SplitAccountsFromUsers` moves sign-in data from `users` to a new `accounts` table and keeps existing rows and ids, so do not remove the volumes for it. Stop the old containers first, because the previous version cannot read the new schema:

```sh
docker compose stop identity-worker identity-api
docker compose up -d --build identity-api identity-worker
```

**Ordering gained a second migration on 2026-12-27.** `ExtendOrders` adds columns to `orders`, fills them in for existing orders, and creates `order_status_history`. It keeps existing orders and their amounts, so do not remove the volumes for it. The previous version cannot place orders on the new schema, so back up the database first if you may need to go back:

```sh
docker compose exec postgres sh -c 'pg_dump -U "$POSTGRES_USER" <ordering_database>' > ordering-backup.sql
```

If you do not have an RSA key pair, install OpenSSL to run the following commands. Generate keys only when none exist; these commands write to the destination paths:

```sh
mkdir -p composes/shared/secrets
openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:2048 -out composes/shared/secrets/jwt-private-key.pem
openssl pkey -in composes/shared/secrets/jwt-private-key.pem -pubout -out composes/shared/secrets/jwt-public-key.pem
```

Keep private keys, passwords, and connection strings local; do not put real values in documentation or Git.

## 2. Validate and start

After preparing all required files, run from the repository root:

```sh
docker compose config --quiet
docker compose up --build -d
docker compose ps
```

Compose starts PostgreSQL, Redis, RabbitMQ, Azurite, five APIs, five workers, Imaging, the API Gateway, and Web. Catalog API waits for Azurite to become healthy, and Web waits for the Gateway.

Imaging removes the background of product photos. It is defined in [imaging/api.yaml](imaging/api.yaml) and needs no extra environment file; [catalog/api.yaml](catalog/api.yaml) sets its address for Catalog (`Services__Imaging__BaseAddress`). Its first build downloads a model of 179 MB, and the container may use up to 2 GB of memory. Nothing waits for it, so you can do without: `docker compose stop imaging-api`. Then only removing backgrounds fails.

Web is defined in [web/web.yaml](web/web.yaml) and needs no extra environment file. It calls the Gateway at `http://api-gateway:8080/` (`ApiGateway__BaseUrl`), because `127.0.0.1` inside the container is the container itself. The `web_data_protection_keys` volume keeps the keys that encrypt sign-in sessions, so recreating the container does not sign users out.

After changing Web code, rebuild only Web:

```sh
docker compose up --build -d web
```

To run Web with the .NET SDK instead, stop the container first because both use port `5111`: `docker compose stop web`, then follow the [Web guide](../src/Web/README.md#run-and-explore).

## 3. Access and inspect

| Service | Address from the development host |
| --- | --- |
| Web storefront | http://localhost:5111 |
| API Gateway | http://localhost:8080 |
| Gateway health | http://localhost:8080/health |
| Scalar API Reference in Development | http://localhost:8080/scalar |
| RabbitMQ Management | http://localhost:15672 |
| PostgreSQL | `localhost:5432` |
| Redis | `localhost:6379` |
| RabbitMQ AMQP | `localhost:5672` |
| Azurite Blob endpoint | http://localhost:10000/<account_name> |

Gateway route groups are `/api/auth`, `/api/users`, `/api/products`, `/api/categories`, `/api/inventory-items`, `/api/carts`, and `/api/orders`. `/media/{**key}` (GET/HEAD) serves product images from Azurite. Service OpenAPI documents are exposed through `/openapi/identity.json`, `/openapi/catalog.json`, `/openapi/inventory.json`, `/openapi/cart.json`, and `/openapi/ordering.json`.

Internal APIs listen on container port `8080`; their individual host port mappings are currently commented out in Compose. Gateway `/health` checks the Gateway itself; inspect `docker compose ps` and individual service logs to check the backend.

```sh
curl -i http://localhost:8080/health
docker compose logs -f api-gateway identity-api identity-worker
```

After startup, the Gateway health request should return HTTP 200. Open Scalar to check that API documents load through the Gateway. This is an additional connectivity check, not verification of data-changing operations or event processing.

Stop the stack with `docker compose down`. PostgreSQL, RabbitMQ, and Azurite (`azurite_data`) data and the Web session keys live in named volumes and are retained after this command; `docker compose down -v` removes them.

To inspect event processing, query the service databases: `outbox_messages` (unpublished rows have `processed_at IS NULL`; `last_error` and `next_attempt_at` show retries) and `inbox_messages` (failed rows have `last_error`; rows with `dead_at` set are not retried).

## Logs

`docker compose logs -f <container>` shows what each service did. Every rejected or failed command has one line with its name, error code and `TraceId`, the same value as `traceId` in the API response:

```text
info: Vendora.BuildingBlocks.Cqrs.RequestLoggingBehavior[0]
      PlaceOrder rejected: Validation inventory_item.insufficient_available_stock (TraceId 00-09c4…-00)
```

| Level | Used for |
| --- | --- |
| `Error` | Something is broken: an unhandled exception, another service failing, a message that will not be retried |
| `Warning` | Worth a look: a 409 from the database, a user without the required role, a message that will be retried |
| `Information` | Changes to business data, and rejected commands |
| `Debug` | Rejected reads, such as an unknown product ID |

The table covers the logs written by Vendora. The frameworks also log SQL statements, HTTP calls between services and requests forwarded by the Gateway at `Information`.

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| Compose reports missing env/secret files | Check paths in `composes/**/*.yaml`; these local files are absent from a fresh clone |
| Docker build fails at `COPY --parents` | Check Docker/BuildKit support for the Dockerfile syntax in use |
| API is unhealthy or reports missing tables | Check connection strings, database permissions, migration logs, and `ASPNETCORE_ENVIRONMENT=Development` |
| API fails at startup with `relation ... already exists` | The database was created before migrations were reset on 2026-12-06. Run `docker compose down -v` |
| Worker logs `PRECONDITION_FAILED - inequivalent arg 'x-queue-type'` and keeps reconnecting | A classic queue with the same name exists from an older checkout. Delete the queue in RabbitMQ Management or run `docker compose down -v` |
| A product variant has no inventory record | `ProductVariantAdded` was published before the Inventory worker had declared its queue. Check `outbox_messages` in Catalog; events already marked processed are not re-sent |
| Gateway returns 404 or 502 | Routes currently live in `src/ApiGateway/appsettings.Development.json`; check the environment, API status, and internal Docker hostnames |
| Gateway is healthy but business operations fail | Check relevant API/worker health and logs; Gateway health does not check every dependency |
| Catalog API does not start or creating a product fails at upload | Check `catalog/environments/azureblob.env`, that its account name/key match `AZURITE_ACCOUNTS`, and that the `object-storage` container is healthy. Catalog creates the `catalog-images` container (public blob read access) at startup, so Catalog API fails to start when Azurite is unreachable |
| Product image URLs return 404 | Image URLs use `AzureBlobStorage:PublicBaseUrl` (`http://127.0.0.1:8080/media`). The Gateway maps `/media/{**key}` to `object-storage:10000/catalogdevaccount/catalog-images/{**key}`; the Azurite account name must be `catalogdevaccount` for this route to work |
| Removing an image background returns 503 `product_image.cutout_unavailable` | Check `docker compose ps imaging-api` and its logs. The Catalog log names the reason: connection refused, the status that Imaging returned, or no answer within 20 seconds |
| Building `imaging-api` fails at `ADD --checksum` | The model is downloaded from GitHub Releases; check that the build can reach `github.com` and `release-assets.githubusercontent.com` |
| Web fails to start with `port is already allocated` or `address already in use` | Another process uses port `5111`, usually Web started with `dotnet run`. Stop it, then run `docker compose up -d web` |
| API rejects JWTs | Check issuer/audience, token expiry, and matching RSA keys |
| Email or event synchronization does not work | Check the worker logs, SMTP, RabbitMQ credentials, queues in RabbitMQ Management, and the `outbox_messages`/`inbox_messages` tables |

## Verification limits

Compose files, configuration, and startup code were checked against the source on 2026-12-06. Container builds, migrations, and cross-service workflows were not run during this documentation update. See also [Web authentication configuration](../src/Web/Features/Authentication/README.md).
