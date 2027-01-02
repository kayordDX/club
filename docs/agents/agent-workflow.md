# Agent Delivery Workflow

Use this for agent-implemented changes. It keeps the loop small: one owner per issue, one PR, deterministic proof, an independent review, and a human merge.

## Flow

1. **Issue or spec** — acceptance criteria and the required proof (test, command, screenshot, or API response). Claim it before starting so two agents do not work on the same task.
2. **Implement** — work in a branch/worktree. Run focused tests while iterating; do not rerun the full suite after every edit.
3. **Open a pull request** — link the issue, summarize the change, list the proof and how to reproduce it. Use the PR template.
4. **CI** — required checks must pass:
   - `test-api` (formatting, build, backend tests)
   - `test-client` (check, lint, generated API drift, docs links, unit tests, isolated browser tests)
   - `test-e2e` when the `e2e` label is added for stack-level changes
5. **Proof** — attach reproducible evidence tied to the PR head:
   - Backend behaviour: focused test name/output, or an API request/response against the seeded Aspire stack.
   - Frontend behaviour: Playwright screenshot or trace, or a short recording.
   - Attach screenshots/traces/recordings directly to the PR body or a PR comment (for example `gh pr comment <pr> --attach <file>#<alt text>` or `gh pr edit <pr> --attach ...`). Never commit proof artifacts to the repository; link CI artifacts or paste small command/test outputs in the PR instead.
   - Proof must exercise the acceptance criteria, not just prove the app boots.
6. **Independent review** — a different agent, with fresh context, reviews the issue, diff, CI results, and proof. It does not edit the branch. It posts a structured verdict with specific findings and either approves or requests changes.
7. **Human gate** — the user approves and merges to `main`. Agents do not merge or push directly to `main`.

## Review rules

- Reviewer checks: acceptance criteria, correctness, regressions, test coverage, project conventions/skills, secrets, and whether the proof actually demonstrates the change.
- Author fixes findings; CI reruns; reviewer re-reviews once.
- Cap at two review rounds, then escalate to the user with the open findings.
- Reviewer trusts passing CI and inspects logs/artifacts instead of rerunning the full suite.

## Repository settings to enforce

Configure a `main` ruleset/branch protection once in GitHub:

- Require pull requests before merging; no direct pushes.
- Require `test-api` and `test-client` status checks.
- Require a review/approval before merging.
- Optionally enable auto-merge after the human approves; merge stays human-triggered.
- Require `e2e` for changes touching the full stack, or run `test-e2e` via its label.

## Practical guardrails

- One agent owns one issue/branch to avoid conflicting edits.
- Never expose or use production credentials; use the seeded development accounts documented in `docs/agent-project-reference.md`.
- Run the relevant full quality gates once before handoff; report failures, skipped checks, and pending CI instead of claiming success.
- Keep proof artifacts small and retention short.

## Seeded development accounts

The Aspire stack seeds deterministic users in Keycloak and the Club database. See **Development Seed Data** in `docs/agent-project-reference.md` for accounts, IDs, and reset instructions.
