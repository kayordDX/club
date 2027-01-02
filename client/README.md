# Club Front End

## Toolchain

Uses SvelteKit 3, configured in `vite.config.ts`, with `#lib/*` subpath imports (see `imports` in `package.json`).
The migration follows the [official SvelteKit 3 guide](https://svelte.dev/docs/kit/migrating-to-sveltekit-3).
Node 26+ is required (the container uses Node 26): the rsvelte compiler needs it.
Lint, format, and type check run through rsvelte (oxlint, oxfmt, and tsrs). `pnpm lint` runs `rsvelte format lint --check`, so it checks both formatting and lint.
TypeScript is `~7.1.2`; rsvelte typecheck uses tsrs 7.1.2.
Other direct dependencies are updated to their latest stable releases.

Run `pnpm install`, `pnpm check`, `pnpm lint`, `pnpm exec vitest run`, and `pnpm build`.
Check service-worker types separately with `pnpm exec tsc -p src/service-worker/tsconfig.json --noEmit`.
`pnpm test:e2e:payments` uses an isolated fixture; the full E2E suite needs the application stack.

Run API generation from the repo root with `mise run api:generate` (or `pnpm api` here). It resolves the API base URL from `API_BASE_URL`, then `aspire describe api --format Json --non-interactive`, then `http://localhost:5000`; validates the OpenAPI document before atomically replacing `swagger.json`; and runs orval, `scripts/gen-remote.mjs`, and formatting. `pnpm api:check` verifies the checked-in generated outputs match `swagger.json` without leaving changes, and `pnpm api:remote` runs only the remote generator (`scripts/gen-remote.mjs`) to preserve SvelteKit 3 `#lib` subpath imports.

Behind a trusted reverse proxy, configure adapter-node `PROTOCOL_HEADER` and `HOST_HEADER`
(and ensure the proxy overwrites those headers) so request origins reflect the public URL.
SvelteKit 3 no longer uses adapter-node `ORIGIN`; a fixed build-time origin can instead be
configured with `paths.origin` in `vite.config.ts`.

### Icons

https://studio.lucide.dev/
https://simpleicons.org/
https://tablericons.com/
https://tabler.io/icons
