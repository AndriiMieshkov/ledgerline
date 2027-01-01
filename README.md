# Ledgerline

[![CI](https://github.com/AndriiMieshkov/ledgerline/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/AndriiMieshkov/ledgerline/actions/workflows/ci.yml)
[![Security](https://github.com/AndriiMieshkov/ledgerline/actions/workflows/security.yml/badge.svg?branch=main)](https://github.com/AndriiMieshkov/ledgerline/actions/workflows/security.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

A secure portfolio and order-management app: an Angular 22 single-page app in front of a
.NET 10 modular monolith with SQL Server.

**What it does.** Ledgerline is a paper-trading app. A user holds cash and positions in a
portfolio and places buy and sell orders. Every order is checked against the available cash, the
shares held and a position-size limit, executed at the instrument's reference price, and
audited. There is no real money and no live market data.

Market orders, and limit orders already at or better than the reference price, fill as soon as
they are placed. Other limit orders stay open, with their cash or shares reserved, until the price
reaches them or they are cancelled. A built-in simulator moves the prices every two seconds.

![Signing in as the demo trader, opening the portfolio and placing a limit order that fills at once](docs/media/place-order.gif)

## Architecture

A modular monolith with four layers (`Domain`, `Application`, `Infrastructure`, `Api`) behind an
Angular single-page app, talking over a versioned REST API described by OpenAPI.

```mermaid
flowchart LR
    subgraph Browser
        SPA["Angular 22 SPA<br/>SessionStore · interceptors · typed client"]
    end
    subgraph Compose["Docker Compose"]
        NGINX["nginx<br/>static files, CSP, /api proxy"]
        subgraph API["ASP.NET Core API (.NET 10)"]
            direction TB
            EP["Api<br/>endpoints · auth · problem details"]
            APP["Application<br/>use cases · decorator pipeline"]
            DOM["Domain<br/>aggregates · state machine · events"]
            INF["Infrastructure<br/>EF Core · Identity · idempotency"]
            EP --> APP --> DOM
            INF --> APP
        end
        DB[("SQL Server 2025")]
        MIG["migrate<br/>one-shot"]
    end
    SPA -- "HTTPS · JWT + refresh cookie" --> NGINX
    NGINX -- "/api/v1" --> EP
    INF -- "least-privilege login" --> DB
    MIG -- "migrations as admin" --> DB
```

Arrows inside the API show compile-time dependencies: everything points at the domain, and
`tests/ArchitectureTests` fail the build if a layer reaches outwards. A command travels through
one pipeline: logging → validation → transaction → idempotency → audit → domain errors → handler
(see [docs/architecture.md](docs/architecture.md)).

**Tech:** .NET 10, ASP.NET Core minimal APIs, EF Core 10, ASP.NET Core Identity with JWT and
rotating refresh tokens, FluentValidation, Serilog, OpenTelemetry, SQL Server 2025 · Angular 22 (standalone,
zoneless, Signal Forms), NgRx SignalStore, Angular CDK, ng-openapi-gen · xUnit v3,
Testcontainers, NetArchTest, Vitest, Playwright · Docker Compose, nginx, GitHub Actions,
CodeQL, Trivy, gitleaks, Dependabot.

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

Sign in at http://localhost:4200 with a demo account. The accounts are seeded only when the
API runs as Development with demo data enabled, which `.env` from `init-env.sh` does; any other
environment has no demo users and no default password.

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
| GET | `/api/v1/portfolios/{id}/value-history?range=` | Stored values over the past hour, day or week |
| GET | `/api/v1/portfolios/{id}/orders?status=&page=&pageSize=` | Newest first, paged |
| GET | `/api/v1/instruments` | Tradable instruments with reference prices |
| POST | `/api/v1/orders` | Trader only; requires `Idempotency-Key`; 201 with `Location`; fills at once when marketable |
| GET | `/api/v1/orders/{id}` | Includes `version` |
| POST | `/api/v1/orders/{id}/cancel` | Trader only; body `{ "version": "..." }`; stale version → 409 |
| GET | `/api/v1/alerts` | The caller's own price alerts |
| POST | `/api/v1/alerts` | Body `{ "symbol", "direction": "Above"\|"Below", "targetPrice" }`; at most 20 per user |
| DELETE | `/api/v1/alerts/{id}` | Own alerts only |

Errors are problem details with a stable `code` and a `correlationId`. See
[docs/architecture.md](docs/architecture.md) for the handler pipeline, error mapping, idempotency
and concurrency rules.

## Screenshots

| Portfolio dashboard | Dark theme |
|---|---|
| ![Portfolio page: total value with the day's gain, value chart and allocation](docs/media/portfolio.png) | ![The same portfolio page in the dark theme](docs/media/portfolio-dark.png) |
| **Positions and order history** | **Order ticket with live estimate** |
| ![Positions with live profit and loss, and the order history with filters by state](docs/media/positions-orders.png) | ![Order ticket for a limit buy of 50 NVDA at 140](docs/media/order-ticket.png) |
| **Portfolios and live market prices** | **Price alerts, announced on every page** |
| ![Portfolio card with its trend line, and the prices of eight instruments](docs/media/portfolios.png) | ![The alerts page with active and triggered alerts, and the message that announced one](docs/media/alerts.png) |
| **Viewer: read-only, no ticket** | **In Polish on a phone** |
| ![A viewer's portfolio page without the New order button](docs/media/viewer.png) | <img src="docs/media/phone-polish.png" alt="The portfolio page in Polish at phone width, dark theme" width="260"> |

Regenerate them against a fresh stack with `cd web && npm run docs:media` (needs Python with Pillow
for the GIF).

## Development

Requirements: .NET SDK 10 (pinned in `global.json`), Node 26 (`.nvmrc`), Docker.

```sh
dotnet test --solution Ledgerline.slnx   # architecture, domain, persistence and API tests
cd web && npm ci && npm test && npm run lint
```

| Suite | What it proves |
|---|---|
| `tests/ArchitectureTests` | Layers depend inwards only |
| `tests/Domain.Tests` | Every order transition and business rule, money rounding, paper execution |
| `tests/Infrastructure.Tests` | EF mapping, concurrency tokens and events against real SQL Server |
| `tests/Api.Tests` | HTTP contract, idempotency, concurrency, the authorisation matrix, IDOR, token and refresh rules |
| `web` (Vitest) | Single-flight refresh, price-stream reconnects, live P&L, price alerts, guards, error mapping, positions maths, the idempotency key and the order ticket's rules |
| `web/e2e` (Playwright) | A trader places an order and sees the position change; a viewer cannot trade |

Persistence and API tests start SQL Server containers with Testcontainers, so Docker must be running.
Stop the Compose stack first on machines with little memory.

End-to-end tests (Playwright) run against the Compose stack, signed in as the demo users:

```sh
docker compose up -d --build
cd web && npm run e2e                  # locally uses the installed Chrome; CI installs Chromium
cd web && npm run lighthouse           # speed, layout shift and size on a simulated slow phone network
```

See what the API does, with traces and metrics in the Aspire dashboard at http://localhost:18888:

```sh
docker compose -f docker-compose.yml -f docker-compose.telemetry.yml up -d --build
docker compose -f docker-compose.yml -f docker-compose.telemetry.yml logs dashboard   # prints the sign-in link
```

![The trace of one order: the HTTP request, the PlaceOrderCommand use case and each SQL statement with its duration](docs/media/trace.png)

Any other OpenTelemetry collector works too: set `OTEL_EXPORTER_OTLP_ENDPOINT` in `.env`
(see [docs/architecture.md](docs/architecture.md#telemetry)).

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

## Patterns

Each pattern has one job here.

| Pattern | Where it lives | Problem it solves |
|---|---|---|
| Clean Architecture dependency rule | Solution layout, [`LayerDependencyTests`](tests/ArchitectureTests/LayerDependencyTests.cs) | Business rules stay free of framework code |
| Aggregate and Value Object (DDD) | [`Portfolio`](src/Domain/Portfolios/Portfolio.cs), [`Money`](src/Domain/Common/Money.cs) | Invariants live in one place; invalid money or quantities cannot exist |
| State | [`OrderState`](src/Domain/Orders/OrderState.cs) | Illegal status changes are impossible, not just discouraged |
| Factory | `Portfolio.PlaceOrder` → `Order.Create` | An order is valid, priced and reserved from the moment it exists |
| Domain Events (Observer) | [`OrderEvents`](src/Domain/Orders/OrderEvents.cs) → [`OrderAuditTrail`](src/Application/Orders/OrderAuditTrail.cs) | Auditing without coupling it to the order logic |
| Command, CQRS-lite and Result | [`PlaceOrder`](src/Application/Orders/PlaceOrder.cs), [`Result`](src/Application/Common/Result.cs) | Separate read and write paths; expected failures are values, not exceptions |
| Decorator | [`Application/Pipeline`](src/Application/Pipeline) | Logging, validation, transactions, idempotency and audit written once |
| Idempotent Receiver | [`IdempotencyDecorator`](src/Application/Pipeline/IdempotencyDecorator.cs), [`idempotency-key.ts`](web/src/app/features/trading/idempotency-key.ts) | Retries and double clicks cannot place an order twice |
| Strategy | Authorisation policies in [`AuthSetup`](src/Api/Auth/AuthSetup.cs); per-type rules in the `PlaceOrder` validator | New rules without growing `if` chains |
| Chain of Responsibility | ASP.NET Core middleware; Angular [`auth`](web/src/app/core/auth/auth.interceptor.ts) and [`problem`](web/src/app/core/http/problem.interceptor.ts) interceptors | Ordered cross-cutting concerns: auth, errors, retry |
| Facade and Adapter | [`portfolio.api.ts`](web/src/app/features/portfolios/portfolio.api.ts), [`portfolio.adapter.ts`](web/src/app/features/portfolios/portfolio.adapter.ts) | Generated client code stays at the edge of the app |
| Store (Flux) | [`SessionStore`](web/src/app/core/auth/session.store.ts) | Predictable session state, easy to test |

## Security

The API was reviewed against the OWASP API Security Top 10 and has a STRIDE threat model; both say
what is covered and what is not. Highlights: deny-by-default policies with an authorisation matrix
test over every endpoint, IDOR-proof object checks, access tokens in memory only, rotating refresh
tokens with reuse detection, rate limits, a strict CSP, least-privilege database login and
containers, and CodeQL, Trivy, NuGet/npm audits and gitleaks in CI. See
[docs/security.md](docs/security.md).

## Decisions

| ADR | Decision |
|---|---|
| [001](docs/adr/001-modular-monolith-clean-architecture.md) | Modular monolith with Clean Architecture |
| [002](docs/adr/002-sql-server-with-ef-core.md) | SQL Server with EF Core |
| [003](docs/adr/003-tokens-in-memory-refresh-in-cookie.md) | Access token in memory, refresh token in an `HttpOnly` cookie |

Releases and their notes are in [CHANGELOG.md](CHANGELOG.md).

## License

[MIT](LICENSE)
