# Agent Instructions

Read [Project Reference](docs/agent-project-reference.md) for layout, commands, quality gates, and domain facts. See [docs/README.md](docs/README.md) for the documentation index. Keep context lean: open only relevant docs and skills, consult skill references on demand, and search instead of dumping generated API clients, EF migrations/snapshots, lockfiles, or large upstream skill references. `docs/archive/` is historical.

## Skills

Before working in an area with a repository skill, read the matching `.agents/skills/<name>/SKILL.md`; use this worktree, not global copies.

| Work | Skill |
| --- | --- |
| Cross-layer feature (backend + client) | `feature` |
| FastEndpoints, API, EF, backend | `api` |
| Aspire lifecycle, diagnostics, or AppHost | `aspire` and the relevant Aspire sub-skill |
| `.svelte`, `.svelte.ts`, `.svelte.js` | `svelte-core-bestpractices`, `svelte-code-writer` |
| `@kayord/ui` components | `ui` |
| TanStack Form / Zod forms | `tanstack-form` |

Give delegated agents the worktree path and explicit skill paths.

## Workflow docs

### Delivery workflow

Agent changes follow `docs/agents/agent-workflow.md`: issue with acceptance criteria, branch/worktree, PR, CI, proof, independent review, human merge. Use `.github/PULL_REQUEST_TEMPLATE.md` when opening a PR.

### Issue tracker

GitHub Issues for `kayordDX/club`; read `docs/agents/issue-tracker.md` before tracker operations.

### Triage labels

Use the default five labels; read `docs/agents/triage-labels.md` before triaging.

### Domain docs

`GLOSSARY.md` and `docs/adr/`; read `docs/agents/domain.md` before domain exploration.

## General

- Iterate with `mise run check` (changed-scoped via task `sources`). Use focused suites from the Project Reference (`mise run test:api:integration --filter-class <FullyQualifiedClassName>`, `mise run test:client:isolated`) and `mise run check:full` only for full local CI-equivalent checks; broad E2E runs in GitHub Actions. Watch loop: `pnpm check:watch` and `pnpm exec vitest watch <test-file>`.
- If summary output hides a passing task, rerun it with `mise run --output interleave <task>`. Before handoff, run `mise run check` plus focused tests; report failures, skipped checks, and pending CI rather than claiming success.
- Docs-only changes: verify referenced paths and run `git diff --check`. Keep verbose output outside the repo; never commit proof artifacts (attach them to the PR or link CI artifacts). Add comments only when valuable. Never commit secrets.

## Frontend

- Use Svelte 5 runes and the remote-function data-access pattern; never call generated browser fetch helpers directly. Use `resolve()` or a typed `ResolvedPathname` for navigation; keep shared code in `#lib/` without cross-route deep imports.
- Use `@kayord/ui` for shared UI and `createAppForm` for forms; follow the relevant skills.

## Backend

- Use file-scoped namespaces and feature folders under `Club.Api/Features/`; propagate cancellation tokens through async operations.

## Tests

- Add tests for new behavior. Backend async test code must pass the test context cancellation token (no `xUnit1051` warnings); use the Project Reference command for one integration-test class.
