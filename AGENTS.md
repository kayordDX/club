# Agent Instructions

## Skills

Before working in an area with a repository skill, read the matching `.agents/skills/<name>/SKILL.md`. Skills are in this worktree; do not substitute global copies. See [Project Reference](docs/agent-project-reference.md) for project-specific paths, workflows, commands, and domain facts.

| Work | Skill |
| --- | --- |
| FastEndpoints, API, EF, backend | `api` |
| Aspire lifecycle, diagnostics, or AppHost | `aspire` and the relevant Aspire sub-skill |
| `.svelte`, `.svelte.ts`, `.svelte.js` | `svelte-core-bestpractices`, `svelte-code-writer` |
| `@kayord/ui` components | `ui` |
| TanStack Form / Zod forms | `tanstack-form` |

Give delegated agents the worktree path and explicit skill paths.

## Agent skills

### Delivery workflow

Agent-implemented changes follow `docs/agents/agent-workflow.md`: issue with acceptance criteria, branch/worktree, PR, required CI checks, attached proof, independent agent review, then human approval and merge. Use `.github/PULL_REQUEST_TEMPLATE.md` when opening a PR.

### Issue tracker

Track issues and specs in GitHub Issues for `kayordDX/club`. Before tracker operations, read `docs/agents/issue-tracker.md`.

### Triage labels

Use the default five triage labels. Before triaging, read `docs/agents/triage-labels.md`.

### Domain docs

Single-context: root `GLOSSARY.md` and `docs/adr/`. Before domain exploration, read `docs/agents/domain.md`.

## General

- During iteration, prefer `mise run check`: mise's affected-task runner checks changed backend/frontend files in parallel using each task's declared sources, usually in ~10–15s. Use `mise run check:api` or `mise run check:client` to force a side, `mise run test:api:integration --filter-class <FullyQualifiedClassName>` for a focused backend integration test, and `mise run test:client:isolated` for isolated browser tests. For longer frontend tasks, use `pnpm check:watch` and `pnpm exec vitest watch <test-file>` when a persistent process is available.
- Full backend integration and Aspire E2E suites run in GitHub Actions. Locally, run `mise run check:full` only when you need all CI-equivalent checks, or run focused tests for changed behavior. Before handoff, run `mise run check` plus any focused tests for affected behavior, then let CI run the broad suites. Report failures, skipped checks, and CI runs still pending; do not claim verification before checks complete.
- For docs-only changes, verify referenced paths and run `git diff --check`.
- Capture verbose check/test output outside the repository; inspect failures and summaries.
- Never commit proof artifacts (screenshots, traces, recordings, logs) to the repository. Attach them to the PR body or a PR comment with `gh pr edit --attach` / `gh pr comment --attach`, or link CI artifacts, and keep test output concise in the PR description.
- Add comments only when they provide real value. Never commit secrets.

## Frontend

- Use Svelte 5 runes and the repository's remote-function data-access pattern; do not call generated browser fetch helpers directly.
- Use `resolve()` or a typed `ResolvedPathname` for navigation.
- Put shared code in `$lib/`; do not deep-import across route trees.
- Use `@kayord/ui` for shared UI and `createAppForm` for forms. Follow the relevant skills for component and form patterns.

## Backend

- Use file-scoped namespaces and feature-based organization under `Club.Api/Features/`.
- Propagate cancellation tokens through async operations.

## Tests

- Add tests for new functionality. Backend tests must pass the test context cancellation token to async operations; keep builds free of `xUnit1051` warnings.
- Use the focused backend test command in the Project Reference when targeting one integration-test class.
