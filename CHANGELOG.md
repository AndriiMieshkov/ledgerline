# Changelog

All notable changes to Ledgerline. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/)
and versions follow [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added

- Optional Aspire dashboard for traces and metrics, in `docker-compose.telemetry.yml`.

## [0.3.0] - 2027-01-01

A product people can use and a system that can be observed: a dashboard with charts, a design in
light and dark, Polish and English, accessibility and performance checked in CI, and OpenTelemetry.

### Added

- Portfolio dashboard: total value with its gain or loss over the past hour, day or week, a value
  chart and the allocation between holdings and cash. All of it follows the live prices.
- `GET /api/v1/portfolios/{id}/value-history`. The server stores each portfolio's value every minute
  and keeps a week.
- Portfolio cards show the live total, the past day's gain or loss and a small trend line, and the
  Portfolios page lists every instrument with its live price.
- The order history can be filtered by state, is grouped by day and loads page by page.
- Demo portfolios start with holdings, orders in every state and a week of simulated history.
- Polish and English. The app starts in the browser's language and a button in the header switches it
  in place: texts, figures, dates, page titles and error messages.
- Telemetry: OpenTelemetry traces from the endpoint through the use case to the SQL statement, a trace
  for every price simulator tick, and metrics. Off until an OTLP endpoint is configured.
- Security: styles need a per-response nonce, so the content security policy no longer allows
  `'unsafe-inline'` anywhere.
- Performance: compressed files that are cached for good, page code that loads while the session is
  restored, and pages that no longer jump while loading. CI checks load time, layout shift and size
  with Lighthouse, and the build fails when the initial bundle passes 400 kB.
- Accessibility: a skip link, focus that follows navigation, the order ticket and removed entries, and
  field errors that screen readers connect to their fields. CI checks every page against WCAG 2.2 AA
  rules in both themes.
- Light and dark themes. The app follows the system theme until the user switches it in the header.

### Changed

- A new visual design built on shared design tokens, with layouts that fit narrow screens.
- The order ticket has separate Buy and Sell buttons, and the app uses one set of icons.
- Dropdowns have their own design, including the open list in browsers that support it.
- The app uses the open-source typeface Instrument Sans, served from its own origin.

### Fixed

- Primary buttons in the dark theme had too little contrast. Playwright now checks the text and
  outline colours of both themes against WCAG AA.

## [0.2.0] - 2026-12-26

Live prices: the market moves by itself, the portfolio follows it without a reload, and alerts tell
the user when a price reaches a level.

### Added

- Price simulator: reference prices take a small random step every two seconds, and resting limit
  orders fill when the price reaches them.
- Live price stream: signed-in clients receive every tick over a SignalR WebSocket at `/hubs/prices`.
- The web app follows the price stream, reconnects by itself with backoff and jitter, and shows the
  connection status in the header.
- Prices, position values, P&L and the order ticket's estimate update live, with an arrow and a
  short tint on each move. Orders, cash and positions refresh by themselves when an order fills.
- Price alerts in the API: `GET`, `POST` and `DELETE /api/v1/alerts`. An alert triggers once, when a
  tick reaches its target. A user can keep 20 and create 10 a minute.
- Alerts page to create, follow and delete price alerts. A triggered alert is announced on every page.
- Audit entries carry the correlation id of the request that caused them.

### Security

- Every API endpoint has a rate limit: 100 requests in a burst and 5 a second per user, unless the
  endpoint has a stricter one.
- The price hub needs the same access token as the API, closes when it expires, and allows 10 open
  connections per user. The token in its URL is kept out of the logs.
- Alerts are private to their owner, also from admins.

### Fixed

- A failed token refresh signs the user out only when the server rejects it, no longer when the
  server cannot be reached.
- A token refresh that finishes after sign-out no longer restores the session.

## [0.1.0] - 2026-12-21

The first release: one secure, tested slice from the browser to the database. A trader signs in,
places paper orders that are risk-checked, filled at the reference price and audited, and sees
the portfolio change; a viewer can read but not trade.

### Trading

- Portfolios with cash, reserved cash, positions and a position-size limit.
- Market and limit orders with an order state machine (New → Accepted → Filled, Cancelled or
  Rejected). Orders reserve cash or shares while they are open.
- Paper execution: marketable orders fill at once at the instrument's reference price; other limit
  orders stay open until cancelled.
- Eight seeded instruments with reference prices.

### API

- Versioned REST API under `/api/v1` with an OpenAPI 3.1 document and problem details with stable
  error codes for every failure.
- `Idempotency-Key` on order placement: a retry replays the stored response, a reused key with a
  different body is rejected, and concurrent duplicates create one order.
- Optimistic concurrency on cancel: a stale version returns 409.
- Every order change and every sign-in event is written to an append-only audit log in the same
  transaction.

### Security

- ASP.NET Core Identity with lockout; 10 minute JWT access tokens held in memory; rotating refresh
  tokens in an `HttpOnly`, `SameSite=Strict` cookie with reuse detection and a CSRF header.
- Roles `viewer`, `trader` and `admin` with deny-by-default policies; object-level checks return
  404 for other users' data.
- Rate limits, CORS allowlist, HSTS, CSP and security headers, request size limits and log masking.
- OWASP API Security Top 10 review and STRIDE threat model in `docs/security.md`.
- CI runs CodeQL, Trivy image scans, NuGet and npm vulnerability audits and gitleaks; a
  full-history gitleaks scan found no secrets.
- Containers run as non-root with read-only filesystems, no capabilities and `no-new-privileges`;
  the web image moved to `nginx/nginx-unprivileged` 1.30.9 after the first Trivy scan.

### Web

- Angular 22 app: zoneless, standalone components, lazy routes, role-aware navigation and guards.
- Portfolio page with a filterable, sortable, virtual-scrolled positions table and computed P&L.
- Order ticket built with Signal Forms: cross-field rules, server errors on the right fields, a
  stable idempotency key across retries, and a reload prompt on conflicts.
- Typed API client generated from the OpenAPI document; CI fails if it drifts.

### Development

- One-command start with Docker Compose: SQL Server, a least-privilege login, migrations as a
  separate step, the API and nginx.
- Development-only demo users, one per role.
- 212 .NET tests (architecture, domain, persistence, API against SQL Server in Testcontainers),
  60 web unit tests and Playwright end-to-end journeys in CI.

### Known limitations

- Reference prices are static, so P&L stays at zero until the week 2 price simulator.
- No MFA, self-service sign-up or password reset.
- Read endpoints are not rate limited; the SPA CSP still allows inline styles.

[0.3.0]: https://github.com/AndriiMieshkov/ledgerline/releases/tag/v0.3.0
[0.2.0]: https://github.com/AndriiMieshkov/ledgerline/releases/tag/v0.2.0
[0.1.0]: https://github.com/AndriiMieshkov/ledgerline/releases/tag/v0.1.0
