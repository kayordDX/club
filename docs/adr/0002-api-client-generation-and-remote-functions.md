# 0002 API client generation and SvelteKit remote functions

- Status: Accepted

## Context

The SvelteKit client needs shared API types/enums plus validated data access, while authentication tokens remain server-side. SvelteKit 3 uses subpath imports, and the API contract changes as FastEndpoints endpoints evolve.

## Decision

- Generate from `client/swagger.json` using `mise run api:generate` from the repository root (or `pnpm api` in `client/`). The driver resolves the API base URL from `API_BASE_URL`, then the running `api` endpoint from `aspire describe api --format Json --non-interactive`, then `http://localhost:5000`. It validates that the fetched document is non-empty JSON with at least one path operation before atomically replacing `swagger.json`; failures leave the existing file untouched.
- Orval emits shared browser types/enums in `client/src/lib/api/generated/` (`#lib/api/generated/`), server transports in `client/src/lib/server/api/generated/`, and server-only Zod schemas in `client/src/lib/server/api/schemas/`.
- `client/scripts/gen-remote.mjs` generates SvelteKit remote functions in `client/src/lib/api/remote/*.remote.ts` (`#lib/api/remote/`). Browser code calls these `query`/`command` functions through `#lib` imports and never calls generated browser fetch helpers or the API directly.
- Authenticated proxying lives in `#lib/server/api/client.ts`; tokens stay server-side. Server-only generated schemas must not be imported into browser components.
- Repository imports use `#lib` and `#lib/*` subpath imports declared in `client/package.json`. Generated output is not hand-edited; regenerate after API changes.

## Consequences

- One canonical generation command and generator (`client/scripts/gen-remote.mjs`) avoid divergent copies and stale ports.
- Generated files must stay in sync with `swagger.json`; API changes are incomplete until regeneration succeeds.
