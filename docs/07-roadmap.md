# 07 — Roadmap

Milestones in build order. Each ends with something that works end to end, and each lists what "done" means. Requirement IDs come from [01-requirements.md](01-requirements.md). Backend work follows the TDD rules in [08-testing.md](08-testing.md).

Order rationale: the core data (Inventory) and manual use come first, because they give a usable app even if receipt scanning slips. Deployment comes before notifications, because push needs HTTPS on a real phone.

## M0 — Skeleton

- Monorepo layout, `McArer.slnx`, `Directory.Build.props`, central packages, `global.json`, `.editorconfig`.
- `McArer.ServiceDefaults`: Serilog, Problem Details, validation filter, health endpoints, JWT validation, internal-key filter, `TimeProvider`.
- `McArer.TestSupport`: Postgres Testcontainers fixture, a test JWT issuer, `FakeTimeProvider` wiring.
- Four empty services answering `/health`. Dockerfiles. `compose.yaml` + `compose.local.yaml` + `init.sh` + Caddyfile.
- `web/` scaffold: Vite + React + TS + Tailwind + shadcn + router + i18n + Query + Zustand, empty pages.
- `ci.yml` green.

**Done when:** `docker compose up` locally shows the empty PWA at `:8080` and every `/api/*/health` returns OK. CI passes on a PR.

## M1 — Identity

AUTH-1..9: register, login, refresh rotation, logout, forgot/reset with `LogEmailSender`, profile, password change, rate limits. Internal user lookup endpoint.

PWA: login, register, forgot/reset pages, session bootstrap, auth middleware.

**Done when:** you can register, log in, reload and stay logged in, log out, and reset a password via the logged link.

## M2 — Inventory core

FRIDGE-1..6, 9, 10 (no invites yet), CAT-1, 2, 6, ITEM-1..8, Today endpoint (NOTIF-1 backend).

- Seed loader + a first catalog of ~50 products to work with (the full ~250 comes in M6).
- Membership filter, items with merging and concurrency, remove.

**Done when:** the API passes all integration tests for the rules in [04-services/inventory.md](04-services/inventory.md#rules-worth-testing-first).

## M3 — PWA core

Fridge list/create/switcher, fridge view (grouping, status, search), item sheet with quick actions, manual add with the product picker, Today page, settings (profile, language, theme), RTL. Generated API types.

**Done when:** one person can run their fridge entirely by hand on a desktop browser and a phone browser, in Hebrew and English.

## M4 — Deploy to Develop

Buy the domain. Cloudflare tunnel + edge stack. Home server setup, secrets, keys. GHCR images, `deploy.yml`, self-hosted runner. Resend domain verified and `ResendEmailSender` live. Backups running.

**Done when:** pushing to `develop` updates `https://dev.<domain>` on its own, the PWA installs on an Android phone and an iPhone, and a password-reset email arrives.

## M5 — Sharing and fridge catalog

FRIDGE-7 (invite links, roles, leave, last-owner rules in the UI), CAT-3..5 (fridge catalog management, create a product from manual add).

**Done when:** two accounts share a fridge via an invite link on two phones and see each other's changes. A homemade dish can be created and added.

## M6 — Receipt scanning

SCAN-1..10, REVIEW-1..7.

- Receipt service: scan endpoints, queue, `Fake` parser first (whole flow testable), then `ClaudeReceiptParser`.
- Full shared catalog (~250 products, drafted with AI, reviewed by the author).
- Receipt eval: collect 15–20 real receipts, compare models/effort, pick the default and record the result in [ADR-0006](adr/0006-receipt-parser-interface.md).
- PWA: capture, image shrinking, progress, review screen, unreviewed-receipt banner.

**Done when:** a real receipt from a real store becomes a reviewed list in the fridge in under a minute, and the eval shows the chosen model's results.

## M7 — Notifications

NOTIF-2..8 (no mute): VAPID, subscriptions, preferences, daily job, service-worker push handling, iPhone install guide, test-notification button.

**Done when:** on Android and on an installed iPhone app, a notification arrives at the set time only when something is due, says the right numbers, opens Today when tapped, and doesn't repeat after a service restart.

## M8 — Release to Prod

- Prod environment on the server, `main` deploys.
- Restore drill from a backup. `deploy/README.md` with setup and restore steps.
- A pass over the docs to match what was built (the docs are part of the deliverable).
- Invite friends.

**Done when:** your household and at least one friend's household use Prod daily for a week.

## After v1

See [backlog.md](backlog.md). The project proposal (הצעת פרויקט) and the project book (ספר פרויקט) for the assignment are written separately, later, from these docs.
