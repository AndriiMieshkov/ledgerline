# ADR-001: Modular monolith with Clean Architecture

- Status: Accepted
- Date: 2026-12-14

## Context

Ledgerline places and tracks orders against a cash-and-positions portfolio. The rules
(cash checks, position limits, the order state machine) are the valuable part and must stay
testable without a web server or a database. One developer builds it, so the cost of
running and deploying several services would outweigh any benefit.

## Decision

Build one deployable .NET application, split into four projects with dependencies pointing inwards:

| Project | Holds | May reference |
|---|---|---|
| `Domain` | Entities, value objects, aggregates, domain events, business rules | nothing outside the base class library |
| `Application` | Use cases (commands and queries), ports, the handler pipeline | `Domain` |
| `Infrastructure` | EF Core, SQL Server, external adapters, health checks | `Application`, `Domain` |
| `Api` | HTTP endpoints, auth, middleware, the composition root | `Application`, `Infrastructure` |

- `Api/Program.cs` is the only composition root. Each layer exposes one `AddX` extension.
- Configuration is bound to typed options classes and validated at startup.
- `tests/ArchitectureTests` (NetArchTest) fails the build when a dependency points the wrong way.

## Consequences

- Business rules are unit-tested without HTTP or SQL.
- Swapping the database or the web framework touches the outer layers only.
- More projects and mapping code than a single-project API; we accept that for the boundaries.
- Modules are folders inside the layers for now. If a module needs to scale or deploy on its
  own (for example the price simulator planned for week 4), it moves out behind a message
  boundary with its own ADR.
