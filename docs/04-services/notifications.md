# Notifications service

Push subscriptions, notification preferences and the daily job. Covers NOTIF-2 to NOTIF-8 in [01-requirements.md](../01-requirements.md). Schema: `notifications` ([02-domain-model.md](../02-domain-model.md#notifications-schema)). Decision record: [ADR-0011](../adr/0011-web-push-vapid.md).

## Tech

- Standard **Web Push** with VAPID keys. No third-party push service account needed. The browser's own push service (Google FCM for Chrome, Apple for Safari, Mozilla for Firefox) delivers it.
- NuGet `Lib.Net.Http.WebPush` for encryption and VAPID signing.
- `BackgroundService` with a `PeriodicTimer` (1 minute) for the daily job.
- Typed `IInventoryClient` for due counts.

## Public endpoints (`/api/notifications`)

| Method | Path | Body → Response | Notes |
|---|---|---|---|
| GET | `/push/vapid-public-key` | → `{ publicKey }` | anonymous. The PWA needs it to subscribe |
| GET | `/push/subscriptions` | → `[{ id, userAgent, createdAt, lastSuccessAt }]` | "your devices" in settings |
| POST | `/push/subscriptions` | `{ endpoint, keys: { p256dh, auth }, userAgent }` → 204 | upsert by endpoint. If the endpoint belonged to another user (shared device), it moves to the caller |
| DELETE | `/push/subscriptions` | `{ endpoint }` → 204 | on "disable on this device" and on logout |
| POST | `/push/test` | → `{ sent: n }` | sends "Notifications work!" to the caller's devices |
| GET | `/preferences` | → `{ enabled, sendTime: "09:00", timeZone, language }` | created with defaults if missing |
| PUT | `/preferences` | `{ enabled, sendTime }` → preferences | send time in 15-minute steps |
| PUT | `/preferences/device` | `{ timeZone, language }` → 204 | the PWA calls this on every start. Time zone validated against the IANA list |

`language` (`he` / `en`) is an extra column on `preferences`. The domain model's table lists the rest.

## Daily job

Every minute:

1. **Candidates:** users with `enabled = true` and at least one subscription.
2. For each, compute local now from `time_zone` (`TimeZoneInfo.FindSystemTimeZoneById`, which accepts IANA ids on Linux). The user is **due** when:
   - local time ≥ `send_time`, **and**
   - local time < `send_time` + 3 hours (a catch-up window: after a short outage the notification still goes out, but someone who turns notifications on at 20:00 isn't pinged at once for "09:00"), **and**
   - there's no `daily_runs` row for `(user_id, local_date)`.
3. Insert the `daily_runs` row for every due user (status `Processing`) **first**. The primary key stops a second send (NOTIF-7).
4. Call Inventory `POST /internal/due-summary` once with all due users and their local dates (batches of 100).
5. Per user: sum `dueToday`, `overdue`, `dueTomorrow`.
6. If `dueToday + overdue = 0` → status `NothingDue`. Otherwise build the payload and send to every subscription:
   - success → update `last_success_at`
   - 404 / 410 → delete that subscription
   - other errors → log. The run is `Sent` if at least one device succeeded, else `Failed`
7. If Inventory is unreachable, **delete** the `Processing` rows just inserted, so the next tick picks those users up again (still inside the catch-up window). Rows that reached `Sent`, `NothingDue` or `Failed` are never retried.

Old `daily_runs` rows (> 30 days) are deleted weekly.

## Payload

Sent as JSON. The PWA's service worker shows it (see [05-frontend.md](../05-frontend.md#push-notifications)):

```json
{
  "title": "McArer",
  "body": "3 items due today, 1 overdue · Tip: 2 more tomorrow",
  "url": "/today",
  "tag": "mcarer-daily"
}
```

- Text built from `he` / `en` templates by `language`, with correct plurals ("1 item" / "3 items"; in Hebrew "פריט אחד" / "3 פריטים").
- The tomorrow tip is only added when `dueTomorrow > 0`.
- The same `tag` means a newer notification replaces an older unread one instead of stacking.
- Web Push options: `TTL` 12 hours (if the phone is off all day, it's dropped instead of arriving tomorrow), urgency `normal`.

## Config

`WebPush:PublicKey`, `WebPush:PrivateKey` (VAPID, generated once per environment, see [06-infrastructure.md](../06-infrastructure.md#secrets)), `WebPush:Subject` (`mailto:` address of the author), `Daily:CatchUpHours` (3), `Daily:TickSeconds` (60).

## Tests (TDD, see [08-testing.md](../08-testing.md))

Unit (with `FakeTimeProvider`):
- "is due" for: before send time, at it, inside the window, after the window, already ran today, time zone across midnight and DST change
- message builder: he/en, plurals, tip only when tomorrow > 0, combined totals across fridges
- result handling: 410 deletes subscription, partial success → `Sent`, all fail → `Failed`

Integration (Testcontainers, fake `IInventoryClient`, fake `IPushSender`):
- full tick: two users, one with items due, one without → one push, two runs
- running the tick twice → still one push (NOTIF-7)
- Inventory down → no run row left behind, next tick retries, then `Sent`. A push-service failure on every device → `Failed`, never retried that day
- subscription upsert moves the endpoint between users
