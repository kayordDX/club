# Documentation

Start with [AGENTS.md](../AGENTS.md) for agent rules and [agent-project-reference.md](./agent-project-reference.md) for project layout, commands, quality gates, and conventions. Task-specific procedures live in `.agents/skills/<name>/SKILL.md` (see the skills table in `AGENTS.md`).

## Active guidance

| Document | Load when |
| --- | --- |
| [agent-project-reference.md](./agent-project-reference.md) | You need layout, commands, quality gates, or core domain facts. |
| [.agents/skills/feature/SKILL.md](../.agents/skills/feature/SKILL.md) | Adding or changing a feature across the API and client; routes to layer skills. |
| [agents/agent-workflow.md](./agents/agent-workflow.md) | Delivering an agent change: issue, branch, PR, CI, proof, review, human merge. |
| [agents/issue-tracker.md](./agents/issue-tracker.md) | Creating, reading, claiming, or triaging GitHub issues. |
| [agents/triage-labels.md](./agents/triage-labels.md) | Applying the default triage labels. |
| [agents/domain.md](./agents/domain.md) | Exploring domain language or decisions. |
| [GLOSSARY.md](../GLOSSARY.md) | You need shared domain vocabulary. |
| [adr/README.md](./adr/README.md) | Checking established architecture/testing decisions before proposing a conflicting one. |

## Domain and operations references

| Document | Scope |
| --- | --- |
| [schema.md](./schema.md) | Current database schema, relationships, and known schema observations (source: `Club.Api/Entities/` and `Club.Api/Data/Config/`). |
| [Payment.md](./Payment.md) | PayFast and Peach provider integration details. |
| [Wallet.md](./Wallet.md) | Wallet money model, transaction ledger, and balance rules. |
| [voucher.md](./voucher.md) | Voucher catalog, contracts, grants, redemption kinds, and gifting. |
| [backend-voucher-payments.md](./backend-voucher-payments.md) | Split payments, facility checkout, voucher payments, and grant issuance behavior. |
| [deployment.md](./deployment.md) | Production SSH/Docker Compose rollout and server configuration. |
| [plans/admin-facility-bookings.md](./plans/admin-facility-bookings.md) | Agreed scope and testing seams for admin facility booking management. |
| [../client/README.md](../client/README.md) | Frontend toolchain, checks, and API generation. |
| [../client/e2e/README.md](../client/e2e/README.md) | Isolated and stack-level browser tests. |
| [../Club.Tests/IntegrationTests/README.md](../Club.Tests/IntegrationTests/README.md) | Backend integration test structure, fixtures, and focused runs. |

Source of truth: code and tests define current behavior; API contracts are defined by `Club.Api/Features/` and `client/swagger.json`; schema details are defined by `Club.Api/Entities/` and `Club.Api/Data/Config/`.

## Historical

These documents are kept for context only; their tooling, paths, and recommendations are superseded by active guidance above:

- [archive/ai.md](./archive/ai.md) — early AI-assisted development recommendations.
- [archive/plan.md](./archive/plan.md) — remote-functions migration audit and cleanup plan.
- [archive/schema-fix.md](./archive/schema-fix.md) — schema fix recommendations companion to `schema.md`.
