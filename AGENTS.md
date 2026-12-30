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

- During iteration, run focused tests for affected code and format/lint changed files rather than rerunning full project checks after every edit. For longer frontend tasks, use `pnpm check:watch` and `pnpm exec vitest watch <test-file>` when a persistent process is available.
- Before handoff, run the relevant full quality gates once, locally or in CI, and inspect their results. Run focused tests for the affected behavior; run broader tests for substantial changes and E2E tests when cross-system behavior warrants them. Report failures, skipped checks, and CI runs still pending; do not claim verification before checks complete.
- For docs-only changes, verify referenced paths and run `git diff --check`.
- Capture verbose check/test output outside the repository; inspect failures and summaries.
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
