# ADR-002: SQL Server with EF Core

- Status: Accepted
- Date: 2026-12-14

## Context

Orders and cash movements need transactions, optimistic concurrency and exact decimal
arithmetic. The target audience (teams on the Microsoft stack) expects SQL Server.
Local development and CI must run the database in a container.

## Decision

- SQL Server 2025 in Docker for development and integration tests, pinned to a CU tag.
- EF Core 10 with fluent configuration in `Infrastructure`; entities carry no EF attributes.
- Money is stored as `decimal(18,4)`; aggregates use a `rowversion` concurrency token.
- Schema changes go through EF migrations, applied as a separate step and never on API startup
  in production.
- The API connects as `ledgerline_app`, a login limited to `db_datareader` and `db_datawriter`.
  Only the one-shot `db-init` container and the migration step use an administrator login.
- Integration tests use Testcontainers with one shared SQL Server container per test collection.

## Consequences

- Real SQL Server behaviour (locking, `rowversion`, collation) is covered by tests; no in-memory provider.
- The SQL Server image is large (about 1.7 GB) and needs about 2 GB RAM, so a first start is slow.
- SQL Server Developer edition is licensed for development and testing only. A public demo
  must run on a database tier licensed for that use.

## Notes

**2026-12-15 — value objects as complex types.** Multi-column value objects (`Money`) map as EF Core
complex types rather than owned entity types. Complex types have value semantics and no hidden key,
match immutable records, and EF Core 10 supports optional ones (`Order.LimitPrice`). Single-value
objects (`Symbol`, `Currency`, `Quantity`, the IDs) map to one column through value converters that
go back through the domain factories, so a corrupt row fails loudly on read.

**2026-12-15 — migrations as a bundle.** `docker compose` builds an EF migration bundle and runs it
once in the `migrate` service, as an administrator, before the API starts. The migration also denies
`UPDATE` and `DELETE` on `AuditEntries` to the application login.
