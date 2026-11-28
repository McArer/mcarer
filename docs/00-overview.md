# 00 — Overview

## What McArer is

McArer is a mobile-first web app that tracks what is in your fridge and when it expires.

The core loop:

1. You come back from the store and photograph the receipt (or upload photos of it).
2. The app reads the receipt, keeps only products that are in the product catalog, and suggests an expiry date for each one (today + the product's typical shelf life).
3. You review the list, fix dates or quantities, add anything the scan missed, and confirm.
4. The items land in your fridge.
5. Once a day, every member of the fridge gets a push notification if something is due today or already overdue. No due items, no notification.

At any time, members can add, edit and remove items by hand. A fridge can be shared by several people, and a person can belong to several fridges.

## Why it exists

- **For real use:** the author's own household and friends' households, to stop throwing away forgotten food.
- **As an assignment and portfolio piece:** a full-stack project with a few backend services, a relational model and a real deployment, shown on GitHub under the [McArer organization](https://github.com/McArer).
- **Maybe later, a product.** Nothing in v1 should block that, but v1 is not built for scale.

## Success looks like

- Adding a full shopping trip takes under a minute, most of it spent glancing at the review list.
- The daily notification is trusted: it only fires when there is something to act on, and acting on it takes one tap per item.
- Two people sharing a fridge always see the same state.
- The codebase is clean enough to show: clear service boundaries, tests that were written first on the backend, and docs that match the code.

## Goals (v1)

- Email + password accounts, with password reset by email.
- Fridges with multiple owners and editors; invite links.
- A shared product catalog (seeded by us) plus a per-fridge catalog for homemade or niche items.
- Receipt intake from one or more photos, in Hebrew or English.
- A review step before anything is added.
- Manual add / edit / remove of items.
- A "Today" view and a daily push notification (due today + overdue, with "due tomorrow" as a tip).
- Runs on a home server behind a Cloudflare Tunnel, with `Develop` and `Prod` environments.

## Non-goals (v1)

Everything here is deliberately postponed. See [backlog.md](backlog.md) for the full list.

- Freezer and pantry inventories (the model allows them; the app does not expose them yet).
- Native iOS/Android apps.
- Offline use.
- Tracking opened vs. closed packages.
- Statistics (the data is recorded, but there is no stats screen).
- Learning from user corrections.
- Barcode scanning.
- Undo, the activity log, account deletion, adding members by username, per-fridge mute.
- A message broker, an API gateway product, distributed tracing.

## Anti-goals (would make it a failure even if it "works")

- **Nagging.** Notifications with nothing actionable, or more than one a day.
- **Chores.** Making users log every small change (this is why open/closed tracking was dropped — see [ADR-0010](adr/0010-no-open-closed-tracking.md)).
- **Keeping receipts.** Receipt images and text are never stored. Only the resulting products are kept.
- **Surprise costs.** An AI bill that grows without a cap.
- **Over-engineering.** Infrastructure the app does not need yet. Every piece must earn its place.

## Glossary

| Term | Meaning |
|---|---|
| **Inventory** | A container of items. v1 has one kind: **Fridge**. Freezer and Pantry are future kinds. |
| **Member** | A user with access to an inventory, as **Owner** or **Editor**. |
| **Shared catalog** | The global list of known products, maintained in the repo. Receipts are matched against it. |
| **Fridge catalog** | Products a fridge's members created themselves (homemade dishes, niche items). Only visible in that fridge, only usable for manual add. |
| **Product** | A catalog entry, e.g. "Milk 3% 1L". Has a default shelf life in days. |
| **Product group** | Groups sized variants for display, e.g. "Milk" holds "Milk 3% 1L" and "Milk 3% 2L". |
| **Item** | A product in a fridge, with a quantity and an expiry date. |
| **Scan** | One receipt-reading job: images or text in, a draft list of items out. |
| **Draft** | The list a scan produces, which the user reviews before confirming. |
| **Due today / overdue / due tomorrow** | Expiry date equal to, before, or one day after the user's local today. |

## Document map

| Doc | What it covers |
|---|---|
| [01-requirements.md](01-requirements.md) | Functional and non-functional requirements, with IDs |
| [02-domain-model.md](02-domain-model.md) | Entities, rules, database schemas |
| [03-architecture.md](03-architecture.md) | Services, how they talk, auth, key flows |
| [04-services/identity.md](04-services/identity.md) | Accounts, login, tokens, password reset |
| [04-services/inventory.md](04-services/inventory.md) | Fridges, members, invites, catalogs, items, Today |
| [04-services/receipt-processing.md](04-services/receipt-processing.md) | Scans, the AI parser interface, the Claude implementation |
| [04-services/notifications.md](04-services/notifications.md) | Push subscriptions, preferences, the daily job |
| [05-frontend.md](05-frontend.md) | PWA stack, screens, state, push, i18n |
| [06-infrastructure.md](06-infrastructure.md) | Repo layout, Docker Compose, Caddy, Cloudflare Tunnel, CI/CD, environments |
| [07-roadmap.md](07-roadmap.md) | Implementation milestones in order |
| [08-testing.md](08-testing.md) | TDD rules for .NET, frontend testing, CI gates |
| [backlog.md](backlog.md) | Everything postponed |
| [adr/](adr/README.md) | One short record per major decision |
