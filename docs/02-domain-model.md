# 02 — Domain model

This is the data each service owns, the rules that keep it correct, and the Postgres tables behind it. Requirements referenced by ID are in [01-requirements.md](01-requirements.md).

## Ownership at a glance

One Postgres server, one schema per service, one database login per service that can only touch its own schema ([ADR-0007](adr/0007-postgres-schema-per-service.md)). **No cross-schema foreign keys or joins.** A `user_id` in the `inventory` schema is just a UUID; Identity is the authority on whether it exists.

| Schema | Owned by | Holds |
|---|---|---|
| `identity` | [Identity](04-services/identity.md) | users, credentials, refresh tokens |
| `inventory` | [Inventory](04-services/inventory.md) | inventories (fridges), memberships, invites, catalogs, items |
| `receipt` | [Receipt Processing](04-services/receipt-processing.md) | scan jobs and their draft results |
| `notifications` | [Notifications](04-services/notifications.md) | push subscriptions, preferences, daily send records |

All IDs are UUIDs (v7, generated in .NET with `Guid.CreateVersion7()` so they sort by time). All timestamps are `timestamptz` in UTC. Expiry and purchase dates are `date` (`DateOnly` in .NET); they have no time or zone.

## Entity diagram

```mermaid
erDiagram
    USER ||--o{ MEMBERSHIP : "has (by id only)"
    INVENTORY ||--o{ MEMBERSHIP : has
    INVENTORY ||--o{ INVITE : has
    INVENTORY ||--o{ ITEM : contains
    INVENTORY ||--o{ PRODUCT : "fridge catalog"
    PRODUCT_GROUP ||--o{ PRODUCT : groups
    PRODUCT ||--o{ ITEM : "is instance of"
    USER ||--o{ SCAN : starts
    USER ||--o{ PUSH_SUBSCRIPTION : has
    USER ||--|| PREFERENCES : has
    USER ||--o{ DAILY_RUN : receives
```

## `identity` schema

ASP.NET Core Identity tables (`AspNetUsers` etc., renamed to snake_case), with one extra column on users.

**users** (Identity's user table)

| Column | Type | Notes |
|---|---|---|
| id | uuid PK | |
| email, normalized_email | text | unique on normalized |
| display_name | text | 1–50 chars |
| password_hash | text | Identity default hasher |
| security_stamp | text | changes on password reset, which invalidates reset tokens |
| created_at | timestamptz | |

**refresh_tokens**

| Column | Type | Notes |
|---|---|---|
| id | uuid PK | |
| user_id | uuid FK → users | cascade delete |
| token_hash | bytea | SHA-256 of the token; the raw token is only ever in the cookie |
| family_id | uuid | all tokens rotated from one login share a family |
| created_at, expires_at | timestamptz | expires 30 days after issue |
| revoked_at | timestamptz null | |
| replaced_by_id | uuid null | set when rotated |
| replaced_at | timestamptz null | when it was rotated; lets a retry within 30 s get the successor instead of tripping reuse detection |

Password reset tokens use Identity's built-in token provider (no table). Lifespan set to 1 hour. They become invalid once used because the reset changes the security stamp.

## `inventory` schema

### inventories

| Column | Type | Notes |
|---|---|---|
| id | uuid PK | |
| kind | text | `Fridge` in v1. `Freezer`, `Pantry` reserved (FRIDGE-10) |
| name | text | 1–50 chars |
| created_by | uuid | user id |
| created_at | timestamptz | |

**About kinds and the "IInventory" idea.** All kinds share the same tables and behaviour in v1. Differences that come later (e.g. freezer shelf lives are longer) go into a small per-kind policy in code, `IInventoryKindPolicy`, chosen by `kind`. v1 has a single `FridgePolicy`. We don't add separate tables per kind; the data is identical.

### memberships

| Column | Type | Notes |
|---|---|---|
| inventory_id | uuid FK | PK part, cascade delete |
| user_id | uuid | PK part |
| role | text | `Owner` or `Editor` |
| joined_at | timestamptz | |

Index on `user_id` (for "my fridges").

### invites

| Column | Type | Notes |
|---|---|---|
| id | uuid PK | |
| inventory_id | uuid FK | cascade delete |
| token_hash | bytea unique | SHA-256 of a 32-byte random token (base64url in the link) |
| created_by | uuid | |
| created_at, expires_at | timestamptz | expires = created + 72h |
| revoked_at | timestamptz null | |

### product_groups (shared only)

| Column | Type | Notes |
|---|---|---|
| id | uuid PK | |
| key | text unique | stable slug from the seed file, e.g. `milk` |
| name_he, name_en | text | |

### products (shared catalog **and** fridge catalogs)

| Column | Type | Notes |
|---|---|---|
| id | uuid PK | |
| key | text unique null | set for shared products (stable seed slug, e.g. `milk-3-1l`), null for fridge products |
| inventory_id | uuid FK null | null = shared; set = belongs to that fridge's catalog (cascade delete) |
| group_id | uuid FK null | |
| name_he, name_en | text null | at least one is set (check constraint) |
| aliases | text[] | shared only; used in the AI prompt |
| default_shelf_life_days | int | 1–3650 |
| is_active | bool | shared products removed from the seed become inactive, not deleted, because items may reference them |
| created_by | uuid null | null for seeded products |
| created_at, updated_at | timestamptz | |

Check: `(inventory_id IS NULL) = (key IS NOT NULL)`, so a product is either shared with a key or fridge-owned without one.
Indexes: `inventory_id`; trigram indexes (`pg_trgm`) on `name_he` and `name_en` for catalog search.

### items

| Column | Type | Notes |
|---|---|---|
| id | uuid PK | |
| inventory_id | uuid FK | cascade delete |
| product_id | uuid FK | restrict delete (CAT-5) |
| quantity | int | ≥ 1 |
| expiry_date | date | |
| source | text | `Receipt` or `Manual` |
| added_by | uuid | |
| added_at, updated_at | timestamptz | |
| xmin | (system) | used as EF Core concurrency token (ITEM-8) |

Index on `(inventory_id, expiry_date)`. There is no unique constraint on `(inventory_id, product_id, expiry_date)`. Merging (REVIEW-6) happens in code inside a transaction, because a constraint would make manual "add a separate one" impossible if we want that later.

### receipt_confirmations

| Column | Type | Notes |
|---|---|---|
| scan_id | uuid PK | makes confirming a receipt draft idempotent (double-tap safe) |
| inventory_id | uuid | |
| item_ids | uuid[] | the items created or merged |
| confirmed_at | timestamptz | |

## `receipt` schema

### scans

| Column | Type | Notes |
|---|---|---|
| id | uuid PK | |
| user_id | uuid | |
| inventory_id | uuid | the fridge the scan was started from (where the draft will be confirmed) |
| status | text | `Pending`, `Processing`, `Completed`, `Failed`, `Confirmed` |
| image_count | int | |
| created_at, completed_at | timestamptz | |
| expires_at | timestamptz | created + 24h; expired rows deleted by a cleanup job |
| draft | jsonb null | list of `{ productId, quantity }` once completed |
| error_code | text null | `ParseFailed`, `Timeout`, `ProviderError`, `NoItemsFound`, `Interrupted` (service restarted mid-scan) |
| provider, model | text | e.g. `Claude`, `claude-opus-5-5` |
| input_tokens, output_tokens | int null | for cost tracking |

Index on `(user_id, created_at)` for the daily limit (SCAN-8). **No image column.** Receipts never touch disk (SCAN-7).

## `notifications` schema

### push_subscriptions

| Column | Type | Notes |
|---|---|---|
| id | uuid PK | |
| user_id | uuid | indexed |
| endpoint | text unique | from the browser's `PushSubscription` |
| p256dh, auth | text | encryption keys from the browser |
| user_agent | text | shown in settings ("Chrome on Android") |
| created_at, last_success_at | timestamptz | |

A send that returns 404/410 deletes the row (the browser dropped the subscription).

### preferences

| Column | Type | Notes |
|---|---|---|
| user_id | uuid PK | created with defaults on first access |
| enabled | bool | default true |
| send_time | time | default 09:00 |
| time_zone | text | IANA id from the browser, e.g. `Asia/Jerusalem`; updated by the app on each start |
| language | text | `he` or `en`, the UI language; used for notification text |

### daily_runs

| Column | Type | Notes |
|---|---|---|
| user_id | uuid | PK part |
| local_date | date | PK part; the user's local date the run is for |
| status | text | `Processing`, `Sent`, `NothingDue`, `Failed` |
| due_today, overdue, due_tomorrow | int | |
| processed_at | timestamptz | |

The PK is what makes NOTIF-7 ("at most once a day") hold across restarts.

## Rules (invariants)

1. A fridge always has at least one owner (FRIDGE-5).
2. Only members can read or change anything inside a fridge. Owners only can manage the fridge and its members (FRIDGE-3, FRIDGE-4).
3. Item quantity is ≥ 1. Removing the last unit deletes the item row.
4. A receipt draft only contains active shared products (CAT-4, SCAN-4).
5. A product used by an item can't be deleted (CAT-5).
6. Item status is computed, never stored: compare `expiry_date` with the **viewer's local today**. The client sends its local date where the server needs it (Today endpoint). The Notifications service computes it from the stored time zone.

| Status | Condition (d = expiry − today, in days) |
|---|---|
| Overdue | d < 0 |
| Due today | d = 0 |
| Due tomorrow | d = 1 |
| Soon | 2 ≤ d ≤ 3 |
| Fine | d > 3 |

## Seed file format

`catalog/shared-catalog.json` at the repo root, edited by pull request. Loaded by Inventory at startup: upsert by `key`, mark missing keys inactive. Validated by a unit test (unique keys, every product's group exists, shelf life in range, at least one name).

```json
{
  "version": 1,
  "groups": [
    { "key": "milk", "he": "חלב", "en": "Milk" }
  ],
  "products": [
    {
      "key": "milk-3-1l",
      "group": "milk",
      "he": "חלב 3% 1 ליטר",
      "en": "Milk 3% 1L",
      "aliases": ["חלב 3%", "חלב טרי 3% 1ל", "MILK 3%"],
      "shelfLifeDays": 7
    }
  ]
}
```
