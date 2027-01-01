# Security

What Ledgerline does to protect its users and data, and why. Decisions are recorded as they are
made. The [OWASP API Security Top 10 review](#owasp-api-security-top-10-2023) and the
[STRIDE threat model](#threat-model-stride) at the end say what is covered and what is not.

## Identity and sessions

| Decision | Where |
|---|---|
| ASP.NET Core Identity; passwords hashed with its PBKDF2 hasher. | `Infrastructure/Identity` |
| Passwords: at least 12 characters with upper case, lower case and a digit (length over composition, NIST SP 800-63B). | `Infrastructure/DependencyInjection.cs` |
| Five failed sign-ins lock the account for 15 minutes. | same |
| Every sign-in failure (unknown email, wrong password, locked account) returns the same 401 and message, and an unknown email still pays for a password hash, so neither the response nor its timing reveals which emails exist. | `AuthService.SignInAsync` |
| Access tokens: JWT, 10 minutes, carrying only the user id, a token id and roles. No personal data, since any holder can read a JWT. | `AccessTokenIssuer` |
| Token validation: issuer, audience, signature (HMAC-SHA256 only), expiry, 30 second clock skew (the framework default of 5 minutes is too lax). | `Api/Auth/AuthSetup.cs` |
| The price hub needs the same token and policy as the API. Browsers cannot set headers on a WebSocket, so on that path only the token is read from the query string. It stays out of the logs: nginx writes none for `/hubs/`, the API logs paths without query strings and masks any `QueryString` property, and the SignalR client's own logging is off. One place remains: when a connection fails, the browser prints the URL to that user's developer console. The token there is their own and lives 10 minutes. A connection closes when its token expires. Authentication is by token, not cookie, so another site cannot open a connection as the user. | `AuthSetup`, `PriceHub`, `web/nginx.conf`, `SensitiveDataMasking` |
| Signing keys only from configuration (user-secrets, environment variables), each with a key id; startup fails on a missing, short or unknown key. Keys rotate without signing users out. | `JwtOptions`, `JwtOptionsValidator` |
| Refresh tokens: 256 random bits, stored only as a SHA-256 hash, rotated on every use; reuse after a 30 second grace window revokes the whole family. | `AuthService.RefreshAsync` |
| Where tokens live and how refresh is protected from CSRF. | [ADR-003](adr/003-tokens-in-memory-refresh-in-cookie.md) |
| Sign-ins, failures, lockouts, reuse detection and sign-outs are written to the audit log. | `AuthService` |

## Authorisation

| Decision | Where |
|---|---|
| Deny by default: a fallback policy requires a signed-in user on every endpoint that does not explicitly opt out (health checks, sign-in, the development OpenAPI document). | `AuthSetup` |
| Roles: `viewer` reads, `trader` reads and trades, `admin` reads every portfolio but does not trade. Endpoints name a policy (`portfolios:read`, `orders:trade`), not roles. | `Policies` |
| Object-level checks in every use case: reads are scoped to the caller's portfolios, changes to the owner. Anything the caller may not see is 404, never 403, so ids cannot be probed. Ownership is checked before the version, so a stale version cannot reveal another user's order. | `Application/Abstractions/Access.cs`, handlers |
| The UI hides what a role cannot do, but the API decides; hiding a button is convenience, not protection. | |

Tests: `tests/Api.Tests/Auth` holds the authorisation matrix (every endpoint against every role),
the IDOR tests, refresh reuse, lockout, and token expiry, tampering and key rotation.

## Abuse and transport

| Decision | Where |
|---|---|
| Rate limits: every API endpoint has one, and a test fails if a new endpoint does not. By default a user may burst 100 requests and sustain 5 a second. Stricter: sign-in 5 per minute and refresh 30 per minute per client IP; orders and new alerts 10 per minute each per user. 429 with `Retry-After`. | `Api/Http/RateLimiting.cs` |
| Price alerts: private to their owner, also from admins; at most 20 per user, counted under a per-user lock so parallel requests cannot exceed it. | `Application/Alerts`, `PriceAlertRepository.cs` |
| Live prices: at most 10 open connections per user (429 beyond that); the hub accepts messages up to 1 KB and has no methods to call. | `Api/Hubs/PriceHub.cs`, `RateLimiting.cs` |
| The client IP comes from `X-Forwarded-For` only when the request came from a configured proxy network, so the header cannot be forged to dodge limits. | `ProxySetup` |
| CORS: only configured origins, with credentials for the refresh cookie; never a wildcard. Compose needs none, because nginx serves the app and the API on one origin. | `CorsSetup` |
| HTTPS redirection, HSTS (one year) outside development. TLS terminates at the proxy in production. | `Program.cs` |
| API responses: `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'`, `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer`, `X-Frame-Options: DENY`. | `SecurityHeadersMiddleware` |
| The SPA (nginx): `script-src 'self'` with no inline scripts; Angular's critical-CSS inlining is off because it relies on an inline event handler. Styles need a nonce that nginx makes for each response and Angular puts on its component styles, so injected CSS is blocked too. Every browser test fails if the policy blocks anything. | `web/nginx.conf`, `web/angular.json` |

## Web app (day 5)

| Decision | Where |
|---|---|
| The access token lives in the `SessionStore` (memory) only; a lint rule bans `localStorage` and `sessionStorage`, and a test checks nothing token-like is stored. | `web/src/app/core/auth`, `eslint.config.js` |
| Refresh is single-flight: parallel 401s share one refresh call, so the refresh token is never presented twice. A request is retried once at most. | `session-refresher.ts`, `auth.interceptor.ts` |
| `bypassSecurityTrust*` is banned by lint; templates contain no inline scripts, so `script-src 'self'` holds. | `eslint.config.js` |
| `returnUrl` after sign-in must be an in-app path (no `//host` or absolute URLs), so sign-in cannot be used as an open redirect. | `safeReturnUrl` |
| Route guards and role-based navigation are convenience; the API enforces the same rules. | `auth.guards.ts` |
| Demo accounts exist only when the Development configuration enables them; Production has no flag and no password. | `DemoData`, `appsettings.Development.json` |
| `npm audit --audit-level=high` fails CI. | `.github/workflows/ci.yml` |

## Input, errors and logs (day 3)

| Decision | Where |
|---|---|
| Request bodies capped at 32 KB. | `Program.cs` |
| Explicit request DTOs with `required` members; unknown JSON fields, numeric enums and numbers sent as strings rejected (no mass assignment, no silent defaults). | `Api/Contracts`, `ApiServices` |
| Problem details with a stable code for every error; a 500 says only "unexpected error" and the correlation id. | `ProblemMapping`, `GlobalExceptionHandler` |
| Logs mask any property named like a password, token, secret, cookie, authorisation header, key or connection string, at any depth; request bodies are never logged. | `SensitiveDataMasking` |
| Traces and metrics hold names, routes, counts and error codes: no request bodies, headers, query string values, SQL parameter values, exception messages or user ids. Hub connections, whose URL has the token, are not traced. A test signs in, puts a token in a URL and searches every span. Portfolio and order ids do appear in paths. | `Telemetry`, `LedgerlineTelemetry`, `TelemetryTests` |
| nginx drops `traceparent`, `tracestate` and `baggage` from callers, so nobody outside chooses trace ids or forces sampling. Telemetry is off until an endpoint is configured. The optional dashboard is for development: it is published on `127.0.0.1` only, asks for a token, and receives telemetry unauthenticated but only over the Compose network. | `web/nginx.conf`, `docker-compose.yml` |
| Caller-supplied correlation ids are accepted only if short and made of safe characters. | `CorrelationIdMiddleware` |
| Audit entries store the correlation id of their request, so an entry leads to its log lines and to the id a user reports. A caller can choose the id, so it is a lead, not proof; the actor comes from the validated token. | `IRequestCorrelation` |

## Data

| Decision | Where |
|---|---|
| The API connects as `ledgerline_app` (read/write data only); migrations run once as an administrator in a separate step. | `db/init`, `docker-compose.yml` |
| Audit entries are append-only: the domain has no way to change them, the DbContext refuses, and the database denies UPDATE and DELETE to the app login. | `AuditEntry`, `LedgerlineDbContext`, initial migration |
| Money is `decimal(18,4)`, never floating point; check constraints back the cash invariants. | ADR-002 |

## Supply chain

| Decision | Where |
|---|---|
| NuGet audit fails the build on known vulnerabilities, including transitive ones; patched versions are pinned centrally when a dependency lags (`Microsoft.Bcl.Cryptography`, Serilog). | `Directory.Packages.props` |
| GitHub Actions pinned by commit SHA; Dependabot for NuGet, npm, Actions and Docker; gitleaks in CI and as a pre-commit hook; secret scanning with push protection on the repository. | `.github/` |
| `dotnet list package --vulnerable --include-transitive` fails the .NET CI job (read as JSON, so the check does not depend on console wording). | `ci.yml` |
| CodeQL (`security-extended`) analyses C#, TypeScript and the workflows; results go to code scanning. | `security.yml` |
| Trivy scans the `api`, `migrate` and `web` images and fails on fixable high or critical vulnerabilities. It runs from the official image pinned by digest, not through `trivy-action`, whose tags were hijacked in a 2026 supply-chain attack. Both scanners also run weekly, because new CVEs are published against unchanged code. | `security.yml` |
| The first Trivy run found 4 critical and 30+ high vulnerabilities in the web image: the `nginxinc/nginx-unprivileged` repository had stopped at nginx 1.30.6, so Dependabot never offered a fix. The image now comes from `nginx/nginx-unprivileged` 1.30.9, with BusyBox patched from Alpine. | `web/Dockerfile` |
| A full-history gitleaks scan (72 commits at v0.1.0) found nothing, so nothing needed rotating. | |

## Runtime

| Decision | Where |
|---|---|
| All images run as non-root users (chiseled .NET images, unprivileged nginx). | Dockerfiles |
| The API and web containers have a read-only root filesystem with a tmpfs `/tmp`, drop every Linux capability and set `no-new-privileges`. | `docker-compose.yml` |
| Compose publishes ports on `127.0.0.1` only; SQL Server is reachable from the host for development, never from the network. | `docker-compose.yml` |
| Demo accounts are seeded only when the environment is Development **and** the Development configuration enables them; `docker-compose.yml` defaults to Production, and no other profile contains a password. `DemoDataTests` covers it. | `Program.cs`, `DemoData` |
| ASP.NET Core data protection keys are in memory only (the chiseled image has no profile directory). Nothing in Ledgerline depends on them: refresh tokens are random values stored as hashes, not protected payloads. Persist and encrypt the key ring before using Identity's email or reset tokens. | |

## OWASP API Security Top 10 (2023)

Reviewed against the v0.2.0 API. ✅ covered, ◐ partly covered, ➖ not applicable today.

| Risk | Status | How Ledgerline handles it | Not covered yet |
|---|---|---|---|
| API1 Broken object level authorisation | ✅ | Every use case scopes reads to the caller's portfolios and changes to the owner; other users' ids return 404. `IdorTests` change ids in the URL for every object route, alerts included; the test was checked by removing the ownership check. | |
| API2 Broken authentication | ✅ | Identity with lockout; one generic sign-in failure with equal timing; 10 minute JWTs with a 30 second skew, HMAC-SHA256 only; rotating refresh tokens stored as hashes with family revocation on reuse; rate-limited sign-in and refresh. | No MFA; no email verification or password reset, because there is no self-service sign-up. |
| API3 Broken object property level authorisation | ✅ | Requests bind to explicit DTOs that reject unknown fields, so a client cannot set ids, owners, status or prices; responses are explicit DTOs without owner ids or internal fields. | |
| API4 Unrestricted resource consumption | ◐ | 32 KB body limit; a rate limit on every API endpoint, stricter on sign-in, refresh, order placement and alert creation; order history pages are capped at 100; alerts are capped at 20 per user; a value history answers with fewer than 200 points and is deleted after a week; open price streams are capped per user. | Limits are counted in memory, so they apply per API instance; no per-query timeout beyond the SQL client default. |
| API5 Broken function level authorisation | ✅ | Deny by default; endpoints name policies, not roles; `AuthorizationMatrixTests` cover every endpoint against every role, and `EndpointInventoryTests` fail when an endpoint is missing from the matrix. | |
| API6 Unrestricted access to sensitive business flows | ◐ | Order placement is limited to 10 per minute per user, idempotent, and risk-checked (cash, holdings, position limit). | No anti-automation beyond rate limits; acceptable for paper money, not for real trading. |
| API7 Server side request forgery | ➖ | The API makes no outbound requests, and no input is ever used as a URL. | Prices come from a built-in simulator, not a remote feed. Revisit when the week 4 message broker arrives. |
| API8 Security misconfiguration | ◐ | Security headers and CSP on the API and SPA; CORS allowlist; HSTS outside development; generic 500s; OpenAPI document only in Development; least-privilege database login and containers; images and code scanned in CI. | TLS is not terminated inside Compose (local HTTP only); the SPA CSP still allows inline styles. |
| API9 Improper inventory management | ✅ | One versioned surface, `/api/v1`, plus one WebSocket hub, `/hubs/prices`. The API is described by a committed OpenAPI document that CI regenerates and diffs; `EndpointInventoryTests` keep the endpoint list, the matrix, the anonymous allowlist and the routes outside `/api` in step. | No deprecation policy yet; there is only one version. |
| API10 Unsafe consumption of APIs | ➖ | Ledgerline consumes no third-party APIs. The web app consumes its own API through a generated, typed client and maps errors through one interceptor. | Applies once external price data is consumed. |

## Threat model (STRIDE)

**Assets:** user credentials and sessions (passwords, refresh tokens, JWT signing keys); portfolio
data and its integrity (cash, positions, orders); the audit log; database and deployment
secrets (`.env`); availability of order placement.

**Trust boundaries:**

```mermaid
flowchart LR
    B["Browser<br/>(untrusted)"] -- "HTTPS in production<br/>JWT + refresh cookie" --> N["nginx<br/>SPA + /api proxy"]
    N -- "Compose network" --> A["API<br/>(.NET 10)"]
    A -- "ledgerline_app login<br/>read/write data only" --> D[("SQL Server")]
    M["migrate<br/>(one-shot, admin)"] --> D
    G["GitHub Actions<br/>Dependabot, registries"] -. "builds images" .-> A
```

1. Browser to nginx and the API: everything the client sends is untrusted.
2. API to SQL Server: the API holds only the least-privilege login; the administrator password
   is used by the one-shot `db-init` and `migrate` steps.
3. Supply chain: packages, base images and CI actions come from third parties.

| Threat | Example against Ledgerline | Mitigation | Residual risk |
|---|---|---|---|
| **S**poofing | Guessing a password; replaying a stolen refresh token; forging a JWT. | The price hub checks the same token and closes when it expires. Lockout and rate limits; refresh rotation with reuse detection revokes the family; signature, issuer, audience and algorithm checks with configured keys. | A stolen access token works for up to 10 minutes. No MFA. |
| **T**ampering | Changing another user's order id in a URL; posting extra fields such as a price for a market order; editing audit rows. | Ownership checks (404); explicit DTOs that reject unknown fields; server-side price; `rowversion` on aggregates; the database denies UPDATE and DELETE on audit rows to the app login. | A database administrator can still change data. |
| **R**epudiation | "I never placed that order." | Every order event, sign-in, failure, lockout and reuse detection is audited with the actor, time, action, entity and correlation id, in the same transaction as the change. | The audit log is in the same database, with no external write-once copy. |
| **I**nformation disclosure | Enumerating emails at sign-in; reading another portfolio; secrets in logs or git; stack traces in errors. | One generic sign-in failure with equal timing; 404 for foreign objects; the price stream carries public prices only, never a user's data; Serilog masking; gitleaks (hook, CI, full history); problem details without internals. | Development logs are verbose by design. |
| **D**enial of service | Flooding any endpoint; oversized bodies; huge page sizes; opening many price streams. | Rate limits with `Retry-After` on every endpoint; 10 open streams per user; 32 KB body cap; page size capped at 100; health checks for orchestration. | Limits are per API instance; no protection against network-level floods (left to the hosting platform). |
| **E**levation of privilege | A viewer placing orders; a client claiming the admin role; container escape. | Policies checked on the server for every endpoint, covered by the matrix and inventory tests; roles come only from the signed token; non-root, read-only containers without capabilities. | Roles are assigned in the database; there is no admin UI or approval flow yet. |
