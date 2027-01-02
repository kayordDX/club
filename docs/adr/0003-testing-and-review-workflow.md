# 0003 Testing seams, proof, and independent review

- Status: Accepted

## Context

Agent-implemented changes need deterministic behavioral evidence, bounded review, and a safe path to production without relying on mocks for core persistence or committing proof artifacts.

## Decision

- **Backend seams:** `Club.Tests/IntegrationTests` uses xUnit v3, `FastEndpoints.Testing`, Shouldly, and Testcontainers Postgres/Redis with a shared `AppFixture` collection and real EF migrations. Keycloak is replaced by `FakeCustomKeycloakService` and `FakeKeycloakSessionService`; authentication uses `TestAuthHandler`/`TestClaims` with `X-Test-User-Id` and `X-Test-Anonymous`. Use `TestDatabase.CreateAsync`/`app.CreateDatabaseAsync` for isolated migration databases and pass the test cancellation token through async calls. Run one class with `mise run test:api:integration --filter-class <FullyQualifiedClassName>`.
- **Frontend seams:** colocated Vitest component tests cover UI behavior; `mise run test:client:isolated` runs the isolated diagnostics and payment browser suites against an isolated SvelteKit dev server and deterministic API fixture; `test-e2e` runs stack-level Playwright tests when the `e2e` label is applied to a pull request (or manually dispatched).
- **Proof:** attach reproducible evidence tied to the PR head and to the acceptance criteria (focused test output, seeded-stack API transcript, Playwright screenshot/trace/recording). Attach screenshots/traces to the PR body/comment or link CI artifacts; never commit proof artifacts to the repository.
- **Review and merge:** changes follow `docs/agents/agent-workflow.md`: issue/spec with acceptance criteria, branch/worktree, PR template, required `test-api`/`test-client` checks, independent review by an agent with fresh context (no branch edits; structured approve/request-changes verdict; at most two rounds), then a human merge gate.

## Consequences

- Tests exercise real database and browser behavior, with fakes confined to external services and auth.
- CI is authoritative for full suites and proof is inspectable without bloating the repository.
