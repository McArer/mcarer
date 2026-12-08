# Backlog — maybe later

Everything deliberately left out of v1, with a note on what it would take. Nothing here is promised. Ordered roughly by how likely it is to be wanted.

## Designed and deferred from v1

These were fully designed, then cut on 2026-11-28 to keep v1 small. The designs below are short but complete enough to build from. Requirement IDs stay reserved in [01-requirements.md](01-requirements.md).

- **Activity log (LOG-1..3).** Table `inventory.activity_entries (id bigint identity PK, inventory_id FK cascade, user_id, occurred_at, type, item_id/product_id uuid null not FK, data jsonb)`, index `(inventory_id, id desc)`. Types: `ItemAdded`, `ItemsAddedFromReceipt`, `ItemUpdated` (`{before, after}`), `ItemRemoved` (`{productId, productName, quantityRemoved, quantityLeft, expiryDate}`), `MemberJoined/Added/Left/Removed/RoleChanged`, `InventoryRenamed`, `ProductCreated/Updated/Deleted`. Each change and its entry are saved in one `SaveChanges`. Endpoint `GET /inventories/{id}/activity?before=&limit=50` (keyset paging, actor names from Identity's lookup). PWA route `/fridges/:id/activity` and a 🕘 button in the fridge header. History starts on the day it ships.
- **Account deletion (AUTH-8).** Blocked while the user is the last owner of a fridge with other members. Fridges where they're the only member are deleted along with the account, and the confirmation screen lists them. Flow: Identity `GET /me/deletion-check` → Inventory `GET /internal/users/{id}/deletion-check` returns `{blockingFridges, soloFridges}` → `DELETE /me {password}` → Inventory and Notifications `DELETE /internal/users/{id}` (idempotent, Inventory refuses with 409 if a blocking fridge appeared) → delete the user. Any failed step stops the flow, and retrying is safe. Until this ships, the author deletes accounts by hand on request.
- **Add member by username (FRIDGE-8).** Add `username` and `normalized_username` to `identity.users` (3–20 chars of `[A-Za-z0-9_.]`, unique regardless of case, `text_pattern_ops` index), set at register and changeable in the profile. `GET /api/identity/users/search?q=` (≥ 3 chars, prefix match, up to 10 `{id, username, displayName}`, never emails, 30 requests per user per minute). Inventory `POST /inventories/{id}/members {userId}` adds an Editor right away, checks the user exists via `/internal/users/lookup`, and is idempotent. Existing users need a username picked on their next login.
- **Per-fridge mute (NOTIF-4).** Table `notifications.fridge_mutes (user_id, inventory_id)` composite PK. `GET/PUT/DELETE /api/notifications/mutes/{inventoryId}`, where PUT checks membership via Inventory `GET /internal/inventories/{id}/members/{userId}`. The daily job drops muted fridges before summing. A muted fridge stays visible in the Today view. The toggle lives in the fridge's settings.
- **Pasted receipt text (SCAN-1).** `POST /scans` takes `text` (≤ 20,000 chars) as an alternative to images, and `ReceiptInput` becomes `Images | Text`. The Claude request sends the text inside a `<receipt>` tag. Add a `scans.input_kind` column.
- **Playwright end-to-end tests.** Run in CI on PRs into `main` against the local compose stack with the `Fake` parser. Flows: register → fridge → manual add. Fake scan → review → change purchase date → confirm. A second user joins by invite link. Today → remove an overdue item.

## Inventories

- **Freezer** inventory kind. Same tables. Needs an `IInventoryKindPolicy` (see [02-domain-model.md](02-domain-model.md#inventories)) and per-kind shelf lives in the catalog (e.g. `shelfLifeDays: { fridge: 7, freezer: 90 }`). Receipt review would let the user pick fridge or freezer per item.
- **Pantry** inventory kind. Longer shelf lives. Probably weekly rather than daily reminders.
- **Moving an item** between inventories (fridge → freezer), recalculating its expiry.

## Receipts and catalog

- **Free local model** for receipt parsing: an `OllamaReceiptParser` against a small vision model on the home server. The interface already supports it ([ADR-0006](adr/0006-receipt-parser-interface.md)). Use the receipt eval to see whether quality is good enough.
- **Learning from corrections**: if a fridge keeps changing a product's date from 7 to 10 days, remember a per-fridge shelf-life override.
- **Promoting fridge products** to the shared catalog (a "suggest for everyone" button feeding a review queue for the author).
- **Admin screen** for the shared catalog instead of editing JSON.
- **Barcode scanning** for manual add (needs a barcode → product mapping, e.g. from Open Food Facts).
- **Reading the purchase date** from the receipt (v1 assumes today; the user can change it).
- **Catalog matching at scale** (option B from the design discussion): when the catalog grows to thousands of products, Claude extracts names and Postgres matches them, instead of sending the whole catalog.
- **PDF receipts and forwarded e-receipt emails.**
- **Share target**: share a receipt image from the gallery straight into McArer (PWA `share_target`).

## Items

- **Undo** for recent actions, built on the activity log's before/after data (needs the activity log first).
- **Removal reasons + waste statistics**: ask "eaten or tossed?" on removal, then show eaten vs. tossed over time and the most-tossed products. Dropped from v1 so removing stays one tap. It needs a `reason` field in `ItemRemoved` data and a reason picker in the app. Removals from before then have no reason.
- **Opened/closed tracking**, if ever wanted again (dropped on purpose: [ADR-0010](adr/0010-no-open-closed-tracking.md)).
- **"Use by" vs. "best before"** date types.
- **Notes** on items.
- **Shopping list** generated from what was eaten or tossed.

## Notifications

- **Separate notifications per fridge** as an option.
- **Snooze** from the notification itself (notification action buttons; support varies by platform).
- **Weekly summary.**

## Accounts and sharing

- **Email verification** at signup.
- **Google sign-in.**
- **Join codes** (short codes typed in) as an alternative to links.
- **Invite approval**: the owner approves people who used a link.
- **Atomic password reset.** If `RevokeAllAsync` fails after `ResetPasswordAsync` succeeded, the reset link is spent and old refresh tokens survive. Wrap both in one transaction, or retry the revoke.
- **Keep the session on refresh 5xx or network errors.** Today any non-OK refresh clears the session. Clear it only on 401, so an Identity restart doesn't log users out.

## App

- **Offline read-only cache** of the fridge (TanStack Query persistence + service worker caching).
- **Native apps** with Capacitor wrapping the same PWA (iOS needs the $99/year Apple Developer Program).
- **Real-time updates** between members (SignalR) instead of refresh-on-focus.

## Infrastructure

- **Message broker** (RabbitMQ + MassTransit) once services need events, e.g. "item expiring" fan-out ([ADR-0004](adr/0004-http-only.md)).
- **API gateway** if there are many clients or services ([ADR-0005](adr/0005-caddy-no-gateway.md)).
- **OpenTelemetry**, Seq or Grafana for logs and traces.
- **Off-site backups** (e.g. encrypted copies to free cloud storage).
- **Cloudflare Access** in front of the Develop environment.
- **Staging** with production-like data.
- **Cloud hosting** if the home server becomes the bottleneck.

## Assignment documents

- Project proposal (הצעת פרויקט) and project book (ספר פרויקט), written from these docs when the course asks for them.
