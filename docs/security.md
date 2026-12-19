# Security

What Ledgerline does to protect its users and data, and why. Decisions are recorded as they are
made; the OWASP API Security Top 10 review follows on day 7.

## Identity and sessions

| Decision | Where |
|---|---|
| ASP.NET Core Identity; passwords hashed with its PBKDF2 hasher. | `Infrastructure/Identity` |
| Passwords: at least 12 characters with upper case, lower case and a digit (length over composition, NIST SP 800-63B). | `Infrastructure/DependencyInjection.cs` |
| Five failed sign-ins lock the account for 15 minutes. | same |
| Every sign-in failure (unknown email, wrong password, locked account) returns the same 401 and message, and an unknown email still pays for a password hash, so neither the response nor its timing reveals which emails exist. | `AuthService.SignInAsync` |
| Access tokens: JWT, 10 minutes, carrying only the user id, a token id and roles. No personal data, since any holder can read a JWT. | `AccessTokenIssuer` |
| Token validation: issuer, audience, signature (HMAC-SHA256 only), expiry, 30 second clock skew (the framework default of 5 minutes is too lax). | `Api/Auth/AuthSetup.cs` |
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
| Rate limits: sign-in 5 per minute and refresh 30 per minute per client IP; orders 10 per minute per user. 429 with `Retry-After`. | `Api/Http/RateLimiting.cs` |
| The client IP comes from `X-Forwarded-For` only when the request came from a configured proxy network, so the header cannot be forged to dodge limits. | `ProxySetup` |
| CORS: only configured origins, with credentials for the refresh cookie; never a wildcard. Compose needs none, because nginx serves the app and the API on one origin. | `CorsSetup` |
| HTTPS redirection, HSTS (one year) outside development. TLS terminates at the proxy in production. | `Program.cs` |
| API responses: `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'`, `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer`, `X-Frame-Options: DENY`. | `SecurityHeadersMiddleware` |
| The SPA (nginx): `script-src 'self'` with no inline scripts; Angular's critical-CSS inlining is off because it relies on an inline event handler. Styles still allow `'unsafe-inline'` for Angular's runtime component styles. | `web/nginx.conf`, `web/angular.json` |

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
| Caller-supplied correlation ids are accepted only if short and made of safe characters. | `CorrelationIdMiddleware` |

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
