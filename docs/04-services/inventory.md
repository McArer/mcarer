# Inventory service

The core of the app: fridges, members, invites, the two catalogs, items and the Today view. Covers FRIDGE, CAT, REVIEW-5/6, ITEM and NOTIF-1 in [01-requirements.md](../01-requirements.md). Schema: `inventory` ([02-domain-model.md](../02-domain-model.md#inventory-schema)).

## Tech

- EF Core 10 + Npgsql, `pg_trgm` extension for catalog search.
- An endpoint filter `RequireMembership(minRole)` on every `/inventories/{id}/...` route. It loads the caller's membership once and puts it in `HttpContext.Items`. No membership → 404. Role too low → 403.
- Business rules live in the entities and small domain services (e.g. `Inventory.RemoveMember`, `Item.Remove(quantity)`), so unit tests can cover them without a database.

## Public endpoints (`/api/inventory`)

All require a JWT. "Owner" means the caller must be an owner of that fridge; otherwise any member.

### Fridges

| Method | Path | Who | Body → Response |
|---|---|---|---|
| GET | `/inventories` | user | → `[{ id, name, kind, role, itemCount, nextExpiryDate }]` |
| POST | `/inventories` | user | `{ name, kind: "Fridge" }` → fridge (caller is owner). Other kinds → 400 |
| GET | `/inventories/{id}` | member | → `{ id, name, kind, role, memberCount }` |
| PATCH | `/inventories/{id}` | owner | `{ name }` → fridge |
| DELETE | `/inventories/{id}` | owner | `{ confirmName }` → 204. 400 if the name doesn't match |

### Members and invites

| Method | Path | Who | Body → Response |
|---|---|---|---|
| GET | `/inventories/{id}/members` | member | → `[{ userId, displayName, role, joinedAt }]` (names from Identity) |
| PATCH | `/inventories/{id}/members/{userId}` | owner | `{ role }` → member. 409 if it would leave no owner |
| DELETE | `/inventories/{id}/members/{userId}` | owner, or self (= leave) | → 204. 409 if it would leave no owner |
| GET | `/inventories/{id}/invites` | owner | → active invites `[{ id, createdBy, expiresAt }]` |
| POST | `/inventories/{id}/invites` | owner | → `{ id, url, expiresAt }`. The url (with the raw token) is returned **only here** |
| DELETE | `/inventories/{id}/invites/{inviteId}` | owner | → 204 (revoke) |
| GET | `/invites/{token}` | user | → `{ inventoryName, invitedByName, expiresAt, alreadyMember }`, or 410 if expired/revoked |
| POST | `/invites/{token}/accept` | user | → `{ inventoryId }`. Idempotent for existing members |

### Catalog

| Method | Path | Who | Body → Response |
|---|---|---|---|
| GET | `/catalog/groups` | user | → shared groups |
| GET | `/catalog/search?q=&inventoryId=` | member of inventoryId | → up to 30 products from the shared catalog **and** that fridge's catalog, each with `scope: "Shared" \| "Fridge"`. Matches names in both languages (trigram similarity + prefix), fridge products ranked first |
| GET | `/inventories/{id}/products` | member | → the fridge catalog |
| POST | `/inventories/{id}/products` | member | `{ nameHe?, nameEn?, groupId?, defaultShelfLifeDays }` → product |
| PATCH | `/inventories/{id}/products/{productId}` | member | same fields → product |
| DELETE | `/inventories/{id}/products/{productId}` | member | → 204, or 409 with the items still using it (CAT-5) |

### Items

| Method | Path | Who | Body → Response |
|---|---|---|---|
| GET | `/inventories/{id}/items` | member | → `[{ id, product: { id, nameHe, nameEn, groupId, scope }, quantity, expiryDate, source, addedBy, addedAt, version }]` plus the groups used. The client groups and sorts (ITEM-5) |
| POST | `/inventories/{id}/items` | member | `{ productId, quantity, expiryDate }` → item. Product must be shared+active or in this fridge's catalog. Merges per REVIEW-6 |
| POST | `/inventories/{id}/items/batch` | member | `{ scanId?, items: [{ productId, quantity, expiryDate, source: "Receipt" \| "Manual" }] }` → items. Rows the user added by hand on the review screen are `Manual`. One transaction, merges per REVIEW-6. **Idempotent on `scanId`**: a second call with the same id returns the first result (guards against double-tap) |
| PATCH | `/inventories/{id}/items/{itemId}` | member | `{ quantity?, expiryDate?, version }` → item, or 409 with the current item (ITEM-8) |
| POST | `/inventories/{id}/items/{itemId}/remove` | member | `{ quantity, version }` → item or 204 if none left |

Quick actions (ITEM-7) map to these: Remove → `remove` (all units), +1/+3/pick a date → `PATCH expiryDate`.

### Today

| Method | Path | Who | Response |
|---|---|---|---|
| GET | `/today?date=YYYY-MM-DD` | user | the caller's local date → `{ overdue: [...], dueToday: [...], dueTomorrow: [...] }`, each item in the same shape as the items list (including `version`) plus its fridge id and name. All the caller's fridges |

## Internal endpoints (`/internal`, `X-Internal-Key` required)

| Method | Path | Used by | Response |
|---|---|---|---|
| GET | `/internal/catalog/shared` | Receipt | all active shared products `{ id, key, nameHe, nameEn, aliases, groupKey, groupNameHe, groupNameEn, defaultShelfLifeDays }` with an `ETag` (the seed version + last update) |
| GET | `/internal/inventories/{id}/members/{userId}` | Receipt | `{ role }` or 404 |
| POST | `/internal/due-summary` | Notifications | `{ users: [{ userId, localDate }] }` → `[{ userId, fridges: [{ inventoryId, name, dueToday, overdue, dueTomorrow }] }]` |

## Extra table for batch idempotency

`receipt_confirmations(scan_id uuid PK, inventory_id uuid, item_ids uuid[], confirmed_at timestamptz)`, written in the same transaction as the batch. (Listed here because it only exists for this endpoint. Also shown in the domain model.)

## Seed loader

A hosted service runs at startup, before the app accepts requests:

1. Read `catalog/shared-catalog.json` (copied into the image at build).
2. Validate it (same checks as the unit test). If invalid, fail startup loudly, so a bad seed never half-applies.
3. In one transaction: upsert groups and products by `key`, set `is_active = false` for shared products whose key is gone, set `is_active = true` for present ones.

## Rules worth testing first

- last owner can't leave, be removed or be demoted. Two owners → either can leave
- editor can't manage members or invites. Non-member gets 404, not 403
- invite: expired → 410, revoked → 410, accepted twice → still one membership
- item add merges with same product + same expiry. Different expiry → new item
- remove partial → quantity drops. Remove all → row gone
- concurrent PATCH with an old version → 409
- product from another fridge's catalog → 400
- deleting a fridge product that's in use → 409
- batch with the same scanId twice → one set of items
- Today: overdue/today/tomorrow split for a given date, includes all fridges of the user and none of others
- due-summary counts per fridge match the Today rules
- seed loader: new keys added, removed keys deactivated, invalid seed fails startup
