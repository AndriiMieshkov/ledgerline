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
| 1 | Logging | Sees every outcome, including validation failures. Logs the request name, duration and error code, never the payload. |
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

## Idempotency

`POST /api/v1/orders` requires an `Idempotency-Key` header (letters, digits, `._:-`, up to 100).
The key is scoped to the caller and the operation and stored with a SHA-256 of the request.

- Same key, same body: the stored response is returned with `Idempotent-Replayed: true`.
- Same key, different body: 422 `idempotency.key_reused`.
- Two identical requests at once: the second waits on the key's row lock, then replays the first.
- If the first attempt throws, its transaction rolls back and the key is free to retry.

## Concurrency

Orders carry a `version` (the SQL Server `rowversion`, base64). Cancelling requires the version the
client last read; a different stored version returns 409. Portfolios and positions have their own
row versions, so two requests that change the same cash or shares cannot both win.
