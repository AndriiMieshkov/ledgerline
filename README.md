# Ledgerline

A secure portfolio and order-management app: an Angular 22 single-page app in front of a
.NET 10 modular monolith with SQL Server.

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
| GET | `/api/v1/portfolios/{id}` | Cash, reserved cash, positions |
| GET | `/api/v1/portfolios/{id}/orders?status=&page=&pageSize=` | Newest first, paged |
| POST | `/api/v1/orders` | Trader only; requires `Idempotency-Key`; 201 with `Location` |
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

Enable the secret-scanning pre-commit hook once per clone: `git config core.hooksPath .githooks`.

## Layout

```
src/Domain           business rules, no dependencies
src/Application      use cases, depends on Domain only
src/Infrastructure   SQL Server, EF Core, adapters
src/Api              HTTP endpoints and the composition root
tests/               architecture, unit and integration tests
web/                 Angular 22 app (standalone, zoneless, strict)
db/init/             database bootstrap run by Compose
docs/adr/            architecture decision records
```

## Decisions

See [docs/adr](docs/adr/README.md).

## License

[MIT](LICENSE)
