---
name: feature
description: Route and checklist for adding or changing a feature across the Club backend and SvelteKit client. Use when a task spans Club.Api endpoints/entities and client remote functions, queries, forms, or pages.
---

# Cross-Layer Feature Workflow

Use this skill as a thin router for full-stack feature work. Read the layer skills it points to instead of duplicating them:

- Backend: [`api`](../api/SKILL.md)
- Frontend: [`svelte-core-bestpractices`](../svelte-core-bestpractices/SKILL.md), [`svelte-code-writer`](../svelte-code-writer/SKILL.md), [`ui`](../ui/SKILL.md), [`tanstack-form`](../tanstack-form/SKILL.md)
- Aspire lifecycle/diagnostics when regenerating the API or running the stack: [`aspire`](../aspire/SKILL.md) and its routed sub-skills
- Delivery rules: [`docs/agents/agent-workflow.md`](../../../docs/agents/agent-workflow.md)

## 1. Clarify acceptance criteria and proof

- Read the issue/spec and record concrete acceptance criteria plus the proof each needs (focused test, command output, API request/response, screenshot/trace, or recording).
- Read [`GLOSSARY.md`](../../../GLOSSARY.md), relevant [`docs/adr/`](../../../docs/adr/README.md) decisions, and the relevant domain/operations doc from [`docs/README.md`](../../../docs/README.md).
- Find the closest existing feature slice and client component/test to follow.
- **Stop:** do not edit until acceptance criteria and proof are clear; surface conflicts with ADRs or missing criteria.

## 2. Backend slice

Read [`api`](../api/SKILL.md) before editing.

1. Scaffold the slice from the repository root:

   ```bash
   mise run new:endpoint -- <Feature> <Action>
   ```

   Feature and Action must be PascalCase; the command refuses to overwrite existing slices/files. It creates `Club.Api/Features/<Feature>/<Action>/Endpoint.cs`, `<Feature><Action>Request.cs`, and a compiling integration test skeleton. The test namespace follows an existing feature test folder's namespace when present; otherwise it is pluralized when `<Feature>` matches an entity name to avoid shadowing `Club.Entities.<Feature>`.

2. Complete the slice under `Club.Api/Features/<Feature>/<Action>/`:
   - Choose the HTTP verb, route, and `Description(x => x.WithName("<Feature><Action>"))`.
   - Put request models next to the endpoint (`<Feature><Action>Request.cs`). Shared response DTOs live in `Club.Api/DTO/`; endpoint-local response types are only for a clear local reason. Never return entities.
   - Choose auth explicitly: authenticated by default; add `AllowAnonymous()` only for public endpoints, or `Policies(Constants.Policy.Manager)` for facility-manager endpoints with route/header facility resolution and facility-scoped queries.
   - Add request-shape validation with `Validator<TRequest>` (consistent 400 + OpenAPI); handle domain/business errors in the handler with `AddError` + `Send.ErrorsAsync`.
   - Only when schema changes are needed, update/create the entity (`Club.Api/Entities/`), EF config (`Club.Api/Data/Config/`), and a migration (`mise run efadd -- <Name>`).
   - Propagate `CancellationToken` through async calls; get the acting user through `Helpers.GetCurrentUserId(HttpContext)` with an explicit unauthorized guard.
3. Write the integration test under `Club.Tests/IntegrationTests/Features/<Feature>/` using [`TestData`](../../../Club.Tests/IntegrationTests/Fixtures/TestData.cs) builders where they fit; pass the test cancellation token through async calls.
4. **Stop/verify:** build and run the focused integration class:

   ```bash
   dotnet build Club.Api/Club.Api.csproj
   mise run test:api:integration --filter-class <FullyQualifiedClassName>
   ```

## 3. Regenerate the API client

- Start/reuse the API through Aspire; generation needs a running API exposing the updated OpenAPI document.
- From the repository root run `mise run api:generate` (or `API_BASE_URL="<api URL>" mise run api:generate`; from `client/`, `pnpm api`). Do not hand-edit generated output. A failed fetch leaves the existing `client/swagger.json` untouched.
- Generated shared types/enums are in `#lib/api/generated/`; generated remote functions are in `#lib/api/remote/*.remote.ts`.
- **Stop/verify:** generation succeeds; inspect generated body schemas for accidental unconditional requirements from conditional validation rules.

## 4. Frontend

Read the Svelte, UI, and TanStack Form skills relevant to the files you touch.

1. Call the API through remote functions from `#lib/api/remote/<tag>.remote.ts`; never call generated browser fetch helpers directly.
2. Use `createQuery` / `createMutation` from `@tanstack/svelte-query` for cached query state. Wrap remote commands as `mutationFn: (variables) => command(variables)` so TanStack context is not forwarded, and refresh/invalidate the affected queries after mutations.
3. Use `createAppForm` from `#lib/components/Form/index.js` for forms, reuse feature-owned Zod schemas, preserve input on failed submits, clear stale errors, and surface failures via `getError`.
4. Use `@kayord/ui` primitives, shared components from `#lib/components/`, and `resolve()`/`ResolvedPathname` for navigation.
5. Add colocated browser tests (`ComponentName.svelte.test.ts` or route `page.svelte.test.ts`) covering loading, success, validation/error, and pending-state behavior. Use shared testing helpers under `#lib/components/testing/`: `createDeferred`, `remoteQuery`, and `pendingRemoteQuery` from [`test-utils.ts`](../../../client/src/lib/components/testing/test-utils.ts), and `createTestQueryClient` from [`query-client.ts`](../../../client/src/lib/components/testing/query-client.ts) in harnesses.
6. **Stop/verify:** run focused tests plus typecheck/lint:

   ```bash
   pnpm --dir client exec vitest run --project client <browser-test-files>
   pnpm --dir client exec vitest run --project server <server-test-files>
   ```

## 5. Verification and delivery

- Run `mise run check` for changed-scoped backend/frontend checks. Use `mise run check:full` only for full local CI-equivalent checks, and `mise run test:client:isolated` for isolated browser suites.
- Produce reproducible proof tied to the acceptance criteria; attach screenshots/traces/command output to the PR or link CI artifacts, never commit proof artifacts.
- Follow [`docs/agents/agent-workflow.md`](../../../docs/agents/agent-workflow.md): open a PR with the template, get CI green, obtain independent review from a fresh agent, and leave merge to the human gate. Add the `e2e` label when the change affects the full stack (auth, routing, API-to-UI flow, or stack-level behavior).

## Command reference

| Command | Purpose |
| --- | --- |
| `mise run new:endpoint -- <Feature> <Action>` | Scaffold endpoint, request, and integration test skeleton. |
| `mise run efadd -- <Name>` | Add an EF Core migration (schema changes only). |
| `mise run api:generate` | Fetch OpenAPI and regenerate client types/transports/remotes. |
| `mise run test:api:integration --filter-class <FullyQualifiedClassName>` | Run one focused backend integration test class. |
| `pnpm --dir client exec vitest run --project client <files>` | Run focused browser component/route tests. |
| `pnpm --dir client exec vitest run --project server <files>` | Run focused server/node unit tests. |
| `mise run check` | Changed-scoped formatting, build, unit, lint, and type checks. |
