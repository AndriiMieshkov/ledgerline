# Architecture notes

The decisions behind the layout are in the [ADRs](adr/README.md). This page explains how a request
moves through the code.

## Request flow

```mermaid
flowchart LR
    client[Client] -->|HTTP /api/v1| mw[Middleware<br/>correlation id, request log,<br/>exception handler]
    mw --> ep[Minimal API endpoint<br/>request DTO → command]
    ep --> pipe[Handler pipeline<br/>decorators]
    pipe --> h[Use-case handler]
    h --> agg[Aggregates<br/>Portfolio, Order]
    h --> repo[Repositories / unit of work]
    repo --> db[(SQL Server)]
    db -. after save .-> ev[Domain events → audit trail]
```

## Command pipeline

Every command handler is wrapped in the same decorators, composed in
`Application/DependencyInjection.cs` (`AddCommand`). Outermost first:

| # | Decorator | Why it sits here |
|---|---|---|
| 1 | Logging | Sees every outcome, including validation failures. Logs the request name, duration and error code, never the payload, and records them as a span and a metric. |
| 2 | Validation | FluentValidation runs before a transaction opens, so bad input costs no database work. |
| 3 | Transaction | One transaction per command. Commits if the pipeline returns; any exception rolls back. |
| 4 | Idempotency | Inside the transaction: the key, the order and the stored response commit together. |
| 5 | Audit | Inside idempotency, so a replay is not audited twice. Records failed attempts. |
| 6 | Domain errors | Innermost: turns a broken rule into a `Result` failure and discards unsaved changes, so audit sees it as a failure. |

Queries use only logging and validation and never open a write transaction.

Successful state changes are audited by `OrderAuditTrail`, a domain event handler. Events are
dispatched after `SaveChangesAsync` succeeds and before the transaction commits, so an order and its
audit entries are stored together or not at all.

## Errors

Every error response is RFC 9457 problem details with a stable `code` and the request's
`correlationId`. `Api/Http/ProblemMapping.cs` is the one place that maps outcomes to status codes:

| Outcome | Status | Example code |
|---|---|---|
| Malformed body, unknown field, missing field | 400 | `http.400`, `request.malformed` |
| Validation failure (with `errors` per field) | 400 | `validation_failed` |
| Unknown portfolio or order | 404 | `portfolio.not_found` |
| Stale version, concurrent change | 409 | `concurrency.conflict` |
| Body over 32 KB | 413 | `http.413` |
| Broken business rule, idempotency key reuse | 422 | `portfolio.insufficient_cash`, `idempotency.key_reused` |
| Anything unexpected | 500 | `server.unexpected` (no details; look up the correlation id in the logs) |

## Paper execution

There is no exchange. `PaperExecution` (a domain service) fills an order as soon as it is placed
when it is marketable at the instrument's reference price: always for a market order, and for a
limit order when the reference is at or below a buy limit, or at or above a sell limit. The fill
goes through `Portfolio.FillOrder`, so cash, positions and the order change in one aggregate
operation and one transaction, and `OrderFilled` is audited like every other change. Other limit
orders stay `Accepted` with their cash or shares reserved until they are cancelled or the price
reaches them.

## Price simulator

`PriceSimulator` (a `BackgroundService` in Infrastructure) stands in for a market data feed. On
every tick, two seconds apart by default, it:

1. sends `AdvancePricesCommand`: each instrument takes one step of `PriceWalk`, a random walk
   bounded to a small percentage per tick, floored above zero and rounded by `Money`;
2. lists the open limit orders the new prices reach and sends one `FillRestingOrderCommand` per
   order, which checks again and fills through `PaperExecution`.

Then it publishes the new prices to connected browsers (see below).

Both commands go through the command pipeline above, each in its own scope and transaction. An order that
cannot fill is logged and does not hold back the others; a tick that fails (say, during a database
restart) is logged and the next one tries again. Every open order is checked on each tick, not only
those whose limit was just crossed, so an order placed while the price moved is not missed.
If the owner cancels at the same moment, the row versions let only one side win. Fills are audited
with the actor `system`.

Settings are under `PriceSimulator`: `Enabled`, `IntervalSeconds`, `MaxMovePercent` and an optional
`Seed` for a repeatable price path. Prices are stored in `Instruments`, so they survive a restart.
Enable it in one API instance only: two would move prices twice as fast.

## Live prices

After each tick the simulator hands the prices to `IPriceFeed`, an Application port that the API
implements with SignalR. `PriceHub` at `/hubs/prices` sends one message, `PricesChanged`, to every
signed-in user:

```json
{"at":"2026-12-23T10:00:00+00:00","prices":[{"symbol":"MSFT","price":{"amount":421.5,"currency":"USD"}}]}
```

- One way: clients call nothing on the hub, and it carries public prices only, never user data.
- WebSockets only. Connect with `skipNegotiation`; without the long-polling fallback there are no
  sticky sessions to arrange.
- Prices are published after the tick's fills are saved, so a client that reloads its orders on a
  tick sees them.
- Best effort: a missed tick is not resent, because the next one carries every price. A client
  loads `GET /api/v1/instruments` first and then follows the stream.
- The connection closes when its access token expires; the client reconnects with a fresh one.

In the web app one connection serves every page: `PriceConnection` adapts the SignalR client to an
observable, `PriceStream` decides when to reconnect, and `PriceStore` holds the latest prices and
the connection status shown in the header.

- Reconnects use exponential backoff from 1 to 30 seconds with jitter, so clients dropped by one
  restart do not all return at once. Only a received price resets the delay.
- An attempt is given up after 10 seconds, because a proxy in front of a dead server can hang.
- An expired token is refreshed first, through the same single-flight refresh as the API calls.
  Only a rejected refresh ends the session; an unreachable server does not sign anyone out.
- Signing out closes the connection, cancels a waiting retry and clears the prices.

The portfolio page overlays streamed prices on the loaded positions as computed signals, so a tick
updates prices, values, P&L and the ticket's estimate without a request. A streamed price counts
only if it arrived after the data was requested, because a reload can be newer while the stream is
down. The page fetches the portfolio and orders again in two cases: when a tick reaches the limit of
an order still shown as open, and after a reconnect. That fetch runs in the background, and a
failure changes nothing on screen.

With several API instances this needs a SignalR backplane, because a tick reaches only the clients
of the instance that ran it.

## Price alerts

A `PriceAlert` belongs to a user, not to a portfolio, and triggers once. It cannot be created at a
level the price has already reached, so an active alert whose target is reached always means the
price crossed it. Each tick runs `TriggerPriceAlertsCommand` after the fills and before the prices
are published, so a client that reloads its alerts on a tick sees the change; the hub itself still
carries public prices only. A tick handles at most 500 alerts and leaves the rest to the next one.

In the web app `AlertStore` lives as long as the session, so a triggered alert is announced on any
page. It compares each tick with the active alerts and asks the API only when one should have
triggered, at most once per tick, and again after a reconnect. The portfolio page uses the same
`TickWatch` for orders that should have filled.

## Portfolio value history

`ValueRecorder` (a second `BackgroundService`) sends `RecordPortfolioValuesCommand` once a minute. It
stores what every portfolio is worth, cash plus positions at the reference price, as one
`ValueSnapshots` row, and deletes rows older than a week, the longest range a chart shows. A minute
that is already stored is skipped, so a restart adds nothing twice.

`GET /api/v1/portfolios/{id}/value-history?range=Hour|Day|Week` returns the last value of every minute,
ten minutes or hour. The database does the thinning, so a week is about 170 points instead of 10,000
rows. The usual ownership check applies: someone else's portfolio is not found.

The web app loads a range once and then continues the line from streamed prices, so the chart moves
without polling. After a lost connection it loads the range again, because the server kept recording.
Both charts are SVG and HTML drawn by Angular templates, without a chart library. Each has a text
form: the value chart reads out points with the arrow keys and offers a table, and the allocation bar
is described by the list under it.

In Development the demo portfolios start with holdings and a simulated week of history, walked back
from the current prices (`DemoPortfolio`).

The Portfolios page shows the past day on every card. A card asks for its history when it scrolls
into view, so a long list (an admin sees every portfolio) does not send one request per portfolio at
once.

## Order history in the browser

The portfolio page keeps two lists of orders apart:

- **The history** is one page of ten, filtered and paged by the API.
- **The open orders** (up to 100) decide whether a tick may have filled something. They cannot come
  from the history, because its page or filter may hide them.

When an order leaves the open list, the page reads that order again before it says "filled": it may
have been cancelled in another tab.

## Idempotency

`POST /api/v1/orders` requires an `Idempotency-Key` header (letters, digits, `._:-`, up to 100).
The key is scoped to the caller and the operation and stored with a SHA-256 of the request.

- Same key, same body: the stored response is returned with `Idempotent-Replayed: true`.
- Same key, different body: 422 `idempotency.key_reused`.
- Two identical requests at once: the second waits on the key's row lock, then replays the first.
- If the first attempt throws, its transaction rolls back and the key is free to retry.

The web order ticket creates its key when it opens. It keeps the key while the outcome of an
attempt is unknown (no response, a 5xx, or `idempotency.in_progress`), so a retry cannot place the
order twice, and takes a new key once the server has answered, because the server replays that
answer for the old key.

## Concurrency

Orders carry a `version` (the SQL Server `rowversion`, base64). Cancelling requires the version the
client last read; a different stored version returns 409. Portfolios and positions have their own
row versions, so two requests that change the same cash or shares cannot both win.

## Telemetry

The API emits OpenTelemetry traces and metrics over OTLP when `OTEL_EXPORTER_OTLP_ENDPOINT` is set;
without it nothing is collected. The other standard `OTEL_*` settings (protocol, headers, sampler)
apply as well. `Api/Telemetry.cs` is the whole setup. `docker-compose.telemetry.yml` adds the Aspire
dashboard to look at the result during development.

| Signal | What |
|---|---|
| Request trace | HTTP endpoint → use case (`PlaceOrderCommand`, …) → SQL statements |
| Simulator trace | `PriceSimulator.Tick` → prices, each fill, alerts → SQL statements |
| `ledgerline.request.duration` | Commands and queries, by name and outcome (`ok`, an error code or `exception`) |
| `ledgerline.simulator.tick.duration` | Ticks, by outcome |
| Built in | HTTP server, Kestrel, rate limiting and .NET runtime metrics |

- The pipeline's outermost decorator creates the use-case spans, so a new command is traced without
  any code of its own. Application uses only `System.Diagnostics`; it does not know OpenTelemetry.
- A refused request (say, not enough cash) has its error code on the span but is not marked as
  failed: it is the system working. Only exceptions are failures.
- The correlation id from an error message is on the request's span and its log lines, and log lines
  carry the trace id, so each leads to the others.
- Health probes and hub connections are not traced. What spans may hold is in
  [security.md](security.md).

## Languages

`web/src/app/core/i18n` holds every text of the app in English and Polish. The English dictionary is
the contract: the Polish one is typed as `Messages`, so a missing text does not compile. Texts with
values are functions, because word order and grammar differ.

`I18n` starts in the browser's first supported language, keeps the user's choice in memory and sets
`lang` on the page. Components read `t()`, a signal, so a switch changes the screen in place: an open
form keeps its input, and errors already shown change with it. `Formats` writes money, numbers and
dates with `Intl` for the same reason; Angular's pipes fix their locale at start-up.

The API stays in English. Each error has a stable `code` (see [Errors](#errors)), and the Polish
dictionary maps codes to texts. An unknown code gets a general message, never an English one.

`web/e2e/language.spec.ts` walks the pages in Polish and fails when an English text from the
dictionary is on screen. Text typed straight into a template that matches no dictionary entry is not
caught, so new text always goes into the dictionaries.

## Accessibility

The target is WCAG 2.2 AA. What the app does beyond semantic HTML:

- **Navigation.** The router loads no page, so nothing would tell a screen reader about a new one. `App`
  moves the focus to `<main>`, whose name is the page's name. A skip link leads there too.
- **Focus.** What disappears with the focus in it hands it on: the closed ticket to the button that
  opened it, a cancelled order or deleted alert to the heading of its list.
- **Forms.** `shared/forms/field-errors.ts` links each error to its control with `aria-describedby`, and
  a refused form puts the focus on its first problem. Errors from the server announce themselves.
- **Colour.** It only repeats what an arrow, a sign or a word says. Selected options and chart colours
  survive Windows high contrast.

`web/e2e/accessibility.spec.ts` walks the app by keyboard and scans every page with axe in both themes.
Such rules find only part of the problems: new screens also need a walk by keyboard. Not covered yet:
messages in the corner disappear after 5 to 10 seconds and cannot be held open.

## Web delivery

nginx serves the static build and adds what the build cannot know (`web/nginx.conf`):

- **Style nonce.** Angular adds component styles at runtime. nginx writes a new nonce into both the page
  and its `Content-Security-Policy` header, and Angular puts it on those styles (`ngCspNonce`). The page
  has no `ETag`: a `304` would pair an old page with a new nonce.
- **Caching.** Files with a hash in their name are cached for good; the page is always asked for again.
  A missing script is a 404, not the page, so a browser never caches HTML as a script.
- **Compression** is for static files only. API answers can hold tokens, and the size of a compressed
  answer can leak what is in it (BREACH).

The app loads a page's code while it restores the session (`core/routing/fetch-page.ts`), and keeps room
for figures that arrive later. `npm run lighthouse` checks the result on a simulated slow phone network;
the limits are in `web/e2e/performance/lighthouse.spec.ts`.

## Web styling

Design tokens (colour, spacing, type and radius) are CSS custom properties in `web/src/styles.scss`,
next to the few styles that several components share: panels, ledger entries, state chips and form
fields. Components use tokens, never raw colours. Each colour token holds its light and dark value in
`light-dark()`, so the theme is one property, `color-scheme`. `ThemeStore` leaves it to the system
until the user picks a theme, and keeps that choice in memory only. `web/e2e/theme.spec.ts` checks
the contrast of the token pairs in both themes.
