# Project Reference for Agents

Load this when the task needs project layout, commands, or domain-specific conventions. Task-specific procedures belong in the relevant skill.

## Project Layout

- `Club.AppHost/`: Aspire orchestration for API, frontend, Postgres, Redis, Keycloak, and Mailpit. Set `AddKeycloak=false` or `AddMailpit=false` to skip those containers for lighter non-auth work.
- `Club.Api/`: .NET 10 FastEndpoints backend.
- `Club.ServiceDefaults/`: Aspire service defaults, telemetry, and health checks.
- `Club.Tests/`: backend tests.
- `client/`: SvelteKit 5 frontend.

## Environment and Workflows

- Fresh frontend checkout: run `pnpm install` in `client/` before checks or package-export verification.
- Before starting/restarting Aspire, inspect `aspire describe --non-interactive`; reuse an existing stack and rebuild only changed resources. Use `--isolated` for a new worktree stack. Discover API ports from Aspire rather than assuming port 5000.
- Scaffold a new endpoint slice and integration test skeleton with `mise run new:endpoint -- <Feature> <Action>` (PascalCase names; refuses to overwrite existing slices/files). See [the cross-layer feature skill](../.agents/skills/feature/SKILL.md).
- API client generation requires a running API. From the repository root, run `mise run api:generate` (or `pnpm api` from `client/`). It resolves the API base URL from `API_BASE_URL`, then the running `api` resource discovered by `aspire describe api --format Json --non-interactive`, then `http://localhost:5000`; validates the OpenAPI document before atomically replacing `client/swagger.json`; and then runs orval, the remote generator, and formatting. A failed fetch leaves the existing `swagger.json` untouched. Never accept an empty `swagger.json`; see `.agents/skills/api/SKILL.md#api-client-generation`. Verify the checked-in generated outputs match `client/swagger.json` offline with `mise run api:check` (also run in CI); it restores the worktree even when drift is found.
- Integration tests use Testcontainers and require Docker to execute; without Docker they can compile only.

## Quality Gates

Fast local check (default; mise runs only tasks whose declared `sources` changed, with backend and frontend tasks in parallel):

```sh
mise run check
```

It runs backend CSharpier format check, solution build, unit tests, frontend rsvelte format and lint check (`pnpm lint`), type-check, related Vitest tests (the server project for TypeScript-only changes, and the browser project when Svelte files change; package/config changes run the full unit suite), and the relative-link docs check (`check:docs`) when docs or skills change. Affected selection uses the merge-base of `HEAD` and `origin/main` (falling back to `HEAD` when unavailable) and includes untracked files, so main-only changes do not trigger tasks and new files are checked. Tasks cache on their declared `sources` and show one summary line per task; rerun with `mise run --output interleave <task>` when you need full output. Backend integration tests and isolated browser tests are skipped unless requested; GitHub Actions runs the full suites.

Side-only checks and focused suites:

```sh
mise run check:api
mise run check:client
mise run check:docs
mise run api:check
mise run test:api:integration --filter-class <FullyQualifiedClassName>
mise run test:client:isolated
```

Full local gates (CI-equivalent, no Aspire-dependent E2E):

```sh
mise run check:full
```

Individual full commands remain available when needed. Frontend, from `client/`:

```sh
pnpm format
pnpm check
pnpm lint
pnpm test:unit
pnpm test:e2e:diagnostics
pnpm test:e2e:payments
```

`pnpm lint` runs `rsvelte format lint --check`, so it checks both formatting and lint in one pass.

Backend, from the repository root:

```sh
dotnet build club.slnx
csharpier check Club.Api Club.Tests Club.ServiceDefaults Club.AppHost
dotnet test Club.Tests/UnitTests/UnitTests.csproj --no-build
dotnet test Club.Tests/IntegrationTests/IntegrationTests.csproj --no-build
```

Use `csharpier format Club.Api Club.Tests Club.ServiceDefaults Club.AppHost` to fix backend formatting. Frontend E2E requires the Aspire stack; start it with `aspire start`, run `pnpm test:e2e` from `client/`, then stop it with `aspire stop`.

Focused backend integration test:

```sh
dotnet test Club.Tests/IntegrationTests/IntegrationTests.csproj -- --filter-class <FullyQualifiedClassName>
# or: mise run test:api:integration --filter-class <FullyQualifiedClassName>
```

## Conventions and Domain Facts

- Frontend style: tabs, double quotes, ES5 trailing commas; backend: 4 spaces. Line length is 160 characters. Filenames use kebab-case; types/components use PascalCase.
- Frontend tests: colocated `ComponentName.svelte.test.ts`; E2E: `client/e2e/feature-name.spec.ts`. Backend tests use xUnit and arrange/act/assert.
- Shared API types come from `#lib/api/generated/` (`client/src/lib/api/generated/`). Browser data access uses `#lib/api/remote/*.remote.ts`, backed by server transports in `#lib/server/api/generated/`; authenticated proxying lives in `#lib/server/api/client.ts`. See `client/orval.config.ts`, `client/scripts/gen-remote.mjs`, and `client/scripts/generate-api.mjs` (`mise run api:generate`) for generation.
- For cached frontend query state, use `@tanstack/svelte-query` (`createQuery` / `createMutation`); wrap remote commands as `mutationFn: (variables) => command(variables)` so TanStack context isn't forwarded. Forms use `createAppForm` in `#lib/components/Form`.
- `@kayord/ui` `Alert.Root` supports `default` and `destructive`; `Button href` accepts `ResolvedPathname`. New dropdowns use its `Select`, not native `<select>`; this version has no `Select.Value`, so render the selected label in `Select.Trigger`. Browser tests click the trigger and an `option` (use `selectOptions()` only for native selects). Check installed component definitions for other variants.
- Booking summary data is split across `bookingGet` (`BookingDTO`) and `bookingGetPath` (`BookingPathDTO`, `GET /booking/{id}/path`). The former includes user, extras, and slot-contract booking data; facility/outlet names come from the latter, not `BookingDTO`. Reuse `BookingPlayers.svelte`, `BookingExtras.svelte`, `#lib/booking/format.ts` (`formatCurrency`, `formatDate`, `formatTime`, `formatDateTime`), `BookingBreadcrumbs`, and `getBookingPayUrl` where applicable.
- API entities are singular PascalCase; DTOs live in `Club.Api/DTO/`. Use `.NET user-secrets` for local secrets.
- In backend tests, pass `TestContext.Current.CancellationToken` (or the FastEndpoints test context's `app.Context.CancellationToken`) through async database, HTTP, and host operations and test helpers. FastEndpoints.Testing `POSTAsync` / `GETAsync<TEndpoint,TReq,TRes>` return `(HttpResponseMessage, TRes?)`; `PUTAsync<TEndpoint,TReq>` returns `HttpResponseMessage`.

## Development Seed Data

Aspire runs the API in Development, where `SeedDbContext.SeedDevelopmentUsers` upserts deterministic local users alongside the Keycloak realm users in `Club.AppHost/keycloak/realms/kayord.json`. All seeded users use password `DevPass123!`; these are local-only credentials.

| User | Email | Password | Access |
| --- | --- | --- | --- |
| `customer` | `customer@club.test` | `DevPass123!` | Plain authenticated customer |
| `member` | `member@club.test` | `DevPass123!` | Customer with active Member contract and R500 wallet balance |
| `manager` | `manager@club.test` | `DevPass123!` | Facility manager for the seeded facilities |
| `admin` | `admin@club.test` | `DevPass123!` | Facility manager for all seeded facilities |
| `fresh` | `fresh@club.test` | `DevPass123!` | New user with no bookings, contracts, or wallet |

Fixed IDs and usernames live in `Club.Api/Data/DevSeedData.cs`; a unit test checks they match the Keycloak realm import. Manager-only API endpoints also require the `X-Facility-Id` header (or a route facility id) for one of the seeded facilities.

Reset local state by stopping Aspire and removing its data volumes (`aspire stop`, then delete the Postgres/Keycloak volumes) or use `aspire start --isolated` for a clean worktree stack.

## Useful References

- Agent delivery workflow: `docs/agents/agent-workflow.md`.
- API endpoint patterns and generation details: `.agents/skills/api/SKILL.md`.
- Aspire workflows: `.agents/skills/aspire/SKILL.md` and its routed sub-skills.
- API docs: `<API URL from aspire describe>/scalar/v1`.
- EF migrations: VS Code tasks or `dotnet ef`.
