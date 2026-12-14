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
