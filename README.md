# Ledgerline

A secure portfolio and order-management app: an Angular 22 single-page app in front of a
.NET 10 modular monolith with SQL Server.

**What it does.** Ledgerline is a paper-trading app. A user holds cash and positions in a
portfolio and places buy and sell orders. Every order is checked against the available cash, the
shares held and a position-size limit, executed at the instrument's reference price, and
audited. There is no real money and no live market data.

Market orders, and limit orders already at or better than the reference price, fill as soon as
they are placed. Other limit orders stay open, with their cash or shares reserved, until they
are cancelled.

> Work in progress. This README grows with the project.

## Quick start

Requirements: Docker with Compose v2.

```sh
./scripts/init-env.sh        # creates or completes .env with random passwords and a signing key
docker compose up --build
```

| URL | What |
|---|---|
| http://localhost:4200 | Web app (nginx, proxies `/api` to the API) |
| http://localhost:8080/health/live | API liveness |
| http://localhost:8080/health/ready | API readiness, includes the database |

Sign in at http://localhost:4200 with a demo account (Development only, seeded on start):

| Email | Role | Can |
|---|---|---|
| `viewer@demo.ledgerline.dev` | viewer | read own portfolio |
| `trader@demo.ledgerline.dev` | trader | read and trade own portfolio |
| `admin@demo.ledgerline.dev` | admin | read every portfolio |

Password for all three: `Ledgerline-demo-2026`.

The first start takes a minute or two while SQL Server initialises. Compose then runs two one-shot
steps before the API: `db-init` creates the least-privilege `ledgerline_app` login, and `migrate`
applies EF Core migrations. The API never migrates the database itself.

## API

Versioned REST under `/api/v1`, described by OpenAPI 3.1 at `/openapi/v1.json` (Development only).
Every endpoint needs a bearer token except sign-in and health checks. See [docs/security.md](docs/security.md).

| Method | Path | Notes |
|---|---|---|
| POST | `/api/v1/auth/login` | `{ email, password }` → access token; sets the refresh cookie |
| POST | `/api/v1/auth/refresh` | Requires `X-Ledgerline-Csrf`; rotates the cookie, returns a new access token |
| POST | `/api/v1/auth/logout` | Requires `X-Ledgerline-Csrf`; revokes the session |
| GET | `/api/v1/portfolios` | The caller's portfolios (all, for an admin) |
| GET | `/api/v1/portfolios/{id}` | Cash, reserved cash, positions with their market price |
| GET | `/api/v1/portfolios/{id}/orders?status=&page=&pageSize=` | Newest first, paged |
| GET | `/api/v1/instruments` | Tradable instruments with reference prices |
| POST | `/api/v1/orders` | Trader only; requires `Idempotency-Key`; 201 with `Location`; fills at once when marketable |
| GET | `/api/v1/orders/{id}` | Includes `version` |
| POST | `/api/v1/orders/{id}/cancel` | Trader only; body `{ "version": "..." }`; stale version → 409 |

Errors are problem details with a stable `code` and a `correlationId`. See
[docs/architecture.md](docs/architecture.md) for the handler pipeline, error mapping, idempotency
and concurrency rules.

## Development

Requirements: .NET SDK 10 (pinned in `global.json`), Node 26 (`.nvmrc`), Docker.

```sh
dotnet test --solution Ledgerline.slnx   # architecture, domain, persistence and API tests
cd web && npm ci && npm test && npm run lint
```

Persistence and API tests start SQL Server containers with Testcontainers, so Docker must be running.
Stop the Compose stack first on machines with little memory.

End-to-end tests (Playwright) run against the Compose stack, signed in as the demo users:

```sh
docker compose up -d --build
cd web && npm run e2e                  # locally uses the installed Chrome; CI installs Chromium
```

Database migrations:

```sh
dotnet tool restore
dotnet ef migrations add <Name> -p src/Infrastructure -s src/Infrastructure -o Persistence/Migrations
```

Run the API outside Docker with secrets in user-secrets:

```sh
dotnet user-secrets --project src/Api set "Database:ConnectionString" "<connection string>"
dotnet user-secrets --project src/Api set "Jwt:ActiveKeyId" "k1"
dotnet user-secrets --project src/Api set "Jwt:SigningKeys:0:Id" "k1"
dotnet user-secrets --project src/Api set "Jwt:SigningKeys:0:Secret" "$(openssl rand -base64 48)"
dotnet user-secrets --project src/Api set "Cors:AllowedOrigins:0" "http://localhost:4200"
dotnet run --project src/Api
```

Web app against the API on your machine (the dev server proxies `/api` to `localhost:8080`):

```sh
cd web && npm start                    # http://localhost:4200
npm run api:generate                   # after an API change: regenerate the typed client
```

The OpenAPI document is rewritten in `docs/openapi/` on every `dotnet build`; CI fails if it or
the generated client is out of date.

Enable the secret-scanning pre-commit hook once per clone: `git config core.hooksPath .githooks`.

## Layout

```
src/Domain           business rules, no dependencies
src/Application      use cases, depends on Domain only
src/Infrastructure   SQL Server, EF Core, adapters
src/Api              HTTP endpoints and the composition root
tests/               architecture, unit and integration tests
web/                 Angular 22 app (standalone, zoneless, strict, Signal Forms, NgRx SignalStore)
docs/openapi/        OpenAPI 3.1 document the web client is generated from
db/init/             database bootstrap run by Compose
docs/adr/            architecture decision records
```

## Decisions

See [docs/adr](docs/adr/README.md).

## License

[MIT](LICENSE)
