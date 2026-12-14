# Contributing

## Workflow

- `main` is protected: every change lands through a pull request with green CI.
- One branch per unit of work, for example `day-2-domain` or `feat/order-ticket`.

## Commit style

[Conventional Commits](https://www.conventionalcommits.org/): `type(scope): summary`.

| Type | Use for |
|---|---|
| `feat` | a user-visible capability |
| `fix` | a bug fix |
| `test` | tests only |
| `docs` | documentation and ADRs |
| `refactor` | code change with no behaviour change |
| `ci` | workflows and pipeline config |
| `chore` | tooling, dependencies, scaffolding |

Keep each commit to one idea, write the summary in the imperative mood, lowercase, no full stop.
Scopes in use: `domain`, `api`, `auth`, `web`, `infra`.

## Secrets

Never commit secrets. Local values go in `dotnet user-secrets` or a git-ignored `.env`
(copy `.env.example`). Enable the gitleaks pre-commit hook once per clone:

```sh
git config core.hooksPath .githooks
```
