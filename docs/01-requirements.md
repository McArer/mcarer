# 01 — Requirements

Each requirement has an ID so tests, issues and PRs can refer to it. **Must** = v1. Anything not here is out of scope for v1 (see [backlog.md](backlog.md)).

Entities named here are defined in [02-domain-model.md](02-domain-model.md).

## Accounts (AUTH)

| ID | Requirement |
|---|---|
| AUTH-1 | A visitor can register with email, password and display name. Emails are unique (case-insensitive) and never shown to other users. |
| AUTH-2 | Password rules: at least 8 characters. No other complexity rules. |
| AUTH-3 | A user can log in with email + password and stays logged in on that device for 30 days of inactivity (refresh token). |
| AUTH-4 | A user can log out, which ends the session on that device only. |
| AUTH-5 | A user can request a password reset. The app always answers "if this email exists, we sent a link" (no account enumeration). The link is valid for 1 hour and works once. |
| AUTH-6 | Resetting the password ends all of that user's sessions. |
| AUTH-7 | A user can change display name and password (password change requires the current password). |
| AUTH-8 | Account deletion. *Deferred, see [backlog](backlog.md#designed-and-deferred-from-v1).* Until then the author deletes an account by hand on request. |
| AUTH-9 | Login is rate-limited: 10 failed attempts per email per 15 minutes. |
| AUTH-10 | No email verification in v1 (see backlog). |

## Fridges and membership (FRIDGE)

| ID | Requirement |
|---|---|
| FRIDGE-1 | Any user can create a fridge (name required). The creator becomes its owner. |
| FRIDGE-2 | A fridge has members with role **Owner** or **Editor**. Multiple owners are allowed. |
| FRIDGE-3 | Owners and editors can view the fridge and add/edit/remove items, and manage the fridge catalog. |
| FRIDGE-4 | Only owners can rename or delete the fridge, add or remove members, change roles, and create or revoke invite links. |
| FRIDGE-5 | Any member can leave a fridge. The last owner cannot leave or be demoted. They must promote someone first, or delete the fridge. |
| FRIDGE-6 | Deleting a fridge requires typing its name to confirm. It removes all items, invites, and fridge catalog products. |
| FRIDGE-7 | **Invite link:** an owner creates a link. It is valid for 72 hours, can be used by multiple people until it expires, and can be revoked. Opening it while logged out leads to login/register, then joins. Joining gives the Editor role. Joining a fridge you're already in does nothing. |
| FRIDGE-8 | Add a member by username. *Deferred, see [backlog](backlog.md#designed-and-deferred-from-v1).* In v1, people join only by invite link (FRIDGE-7). |
| FRIDGE-9 | A user sees a list of all their fridges and can switch between them. The app remembers the last one opened. |
| FRIDGE-10 | v1 only creates inventories of kind `Fridge`. The API rejects other kinds. |

## Catalog (CAT)

| ID | Requirement |
|---|---|
| CAT-1 | There is one **shared catalog**, maintained as a seed file in the repo and loaded into the database on deploy. Users cannot edit it from the app. |
| CAT-2 | Each shared product has: Hebrew name, English name, aliases (receipt abbreviations, alternative spellings), a product group, and a default shelf life in days. |
| CAT-3 | Each fridge has its own **fridge catalog**. Any member can create, edit and delete products there: name (one language is enough), optional group (existing shared group or none), default shelf life. |
| CAT-4 | Fridge catalog products are only offered in that fridge's manual add. They are never matched from receipts. |
| CAT-5 | A fridge catalog product that is still used by items can't be deleted. The app says which items use it. |
| CAT-6 | Initial seed: ~200–300 common Israeli supermarket fridge products, drafted with AI help during implementation and reviewed by the author. |

## Receipt intake (SCAN)

| ID | Requirement |
|---|---|
| SCAN-1 | From a fridge, a member starts a scan with 1–5 photos (camera or gallery). Pasting receipt text is deferred (backlog). |
| SCAN-2 | Supported image formats: JPEG, PNG, WebP. The app shrinks images before upload (longest side ≤ 2000 px, ≤ 1.5 MB each). |
| SCAN-3 | Receipts may be in Hebrew, English or mixed, from any store. |
| SCAN-4 | The scan returns only products that match the shared catalog. Everything else (non-food, unknown lines, totals, discounts) is dropped silently. |
| SCAN-5 | Quantities on the receipt are kept ("2 × Milk" → quantity 2). Weighed items (produce by kg) get quantity 1. The same product on several lines is merged. |
| SCAN-6 | The scan takes a few seconds to tens of seconds. The app shows progress and can be left. Results wait for 24 hours. |
| SCAN-7 | Receipt images are never stored. They are held in memory only while the scan runs. |
| SCAN-8 | Each user may start at most **20 scans per day**. Above that, the app explains the limit and offers manual add. |
| SCAN-9 | If the scan fails (AI error, timeout, unreadable image), the user sees a clear message and can retry or add items manually. A failed scan counts toward the limit (otherwise a broken image could be retried forever). |
| SCAN-10 | The parser is behind an interface so the AI provider can be replaced by configuration (see [ADR-0006](adr/0006-receipt-parser-interface.md)). |

## Review (REVIEW)

| ID | Requirement |
|---|---|
| REVIEW-1 | The review screen shows each matched product with its name, group, quantity and a suggested expiry date. |
| REVIEW-2 | The **purchase date** is shown at the top, defaulting to today. Changing it moves every suggested date that the user hasn't edited by hand. |
| REVIEW-3 | Suggested expiry = purchase date + the product's default shelf life. |
| REVIEW-4 | The user can change any item's quantity and expiry date, remove items from the list, and **add items manually** (same picker as manual add: shared + fridge catalog). |
| REVIEW-5 | Confirming adds all the listed items to the fridge in one action. Nothing is added before confirming. |
| REVIEW-6 | If the fridge already has an item with the same product and the same expiry date, the quantities are added to it instead of creating a duplicate. |
| REVIEW-7 | Leaving the review without confirming keeps the draft until the scan expires (24h). It can be reopened from the fridge screen. |

## Items (ITEM)

| ID | Requirement |
|---|---|
| ITEM-1 | An item has: product, quantity (whole number ≥ 1), expiry date, who added it and when, and its source (receipt or manual). |
| ITEM-2 | **Manual add:** search the shared + fridge catalog by name in either language. If nothing fits, create a fridge catalog product on the spot. Then set quantity and expiry (prefilled: today + shelf life). |
| ITEM-3 | **Edit:** change quantity and expiry date. Changing the product means removing the item and adding a new one. |
| ITEM-4 | **Remove:** choose how many (default: all). No reason is asked; removal reasons come back with waste stats (see backlog). If some units remain, the item stays with the lower quantity. |
| ITEM-5 | **Fridge view:** items grouped by product group, groups sorted by their earliest expiry, items in a group sorted by expiry. Each item shows a status: overdue, due today, due tomorrow, within 3 days, or fine. Overdue items stay in the fridge until someone removes them. |
| ITEM-6 | The fridge view can be filtered by name. |
| ITEM-7 | Quick actions from the Today view and from an item: **Remove**, **+1 day**, **+3 days**, **pick a date**. |
| ITEM-8 | When two members edit the same item at the same time, the second save fails with "this item changed, here is the latest version" instead of silently overwriting. |

## Today view and notifications (NOTIF)

| ID | Requirement |
|---|---|
| NOTIF-1 | The **Today** view lists, across all of the user's fridges: overdue items, items due today, and, as a separate "tip" section, items due tomorrow. Each with quick actions (ITEM-7). |
| NOTIF-2 | Once a day, at the user's chosen time (default 09:00, in the user's time zone), the user gets **one** push notification combining all their fridges, **only if** there is at least one item due today or overdue. Items due tomorrow alone never trigger a notification. |
| NOTIF-3 | Notification text (example): "3 items due today, 1 overdue · Tip: 2 more tomorrow". Tapping it opens the Today view. |
| NOTIF-4 | Every member of a fridge is notified about it. Per-fridge mute: *Deferred, see [backlog](backlog.md#designed-and-deferred-from-v1).* |
| NOTIF-5 | A user can enable push per device. The app asks for permission only after the user taps "Enable notifications" (never on first load). |
| NOTIF-6 | A user can change the send time and turn notifications off entirely. |
| NOTIF-7 | A notification is sent at most once per user per local day, even if the service restarts. |
| NOTIF-8 | No email notifications. |

## Activity log (LOG)

LOG-1..3: the whole activity log. *Deferred, see [backlog](backlog.md#designed-and-deferred-from-v1).*

## App-wide (APP)

| ID | Requirement |
|---|---|
| APP-1 | UI in **Hebrew and English**, switchable, with full right-to-left layout for Hebrew. Default: the device language if Hebrew, else English. |
| APP-2 | Light and dark mode, following the system setting by default. |
| APP-3 | Installable as a PWA on Android, iPhone (iOS 16.4+) and desktop. On iPhone, a one-time guide explains *Share → Add to Home Screen*, needed for push. |
| APP-4 | Usable on a phone screen (360 px wide and up) and on desktop. |
| APP-5 | Accessible: proper labels, keyboard use on desktop, readable contrast in both modes. |

## Non-functional (NFR)

| ID | Requirement |
|---|---|
| NFR-1 | **Scale:** tens of users, a handful of fridges each, hundreds of items per fridge. No design work for more. |
| NFR-2 | **Cost:** $0/month for hosting. Only paid items: the domain (~$10/year), Claude API usage (capped by SCAN-8), and nothing else. Email via a free tier. |
| NFR-3 | **Privacy:** no receipts stored (SCAN-7). Personal data kept: email, display name, password hash, push endpoints, preferences. The Claude API receives receipt images; nothing that identifies the user is sent with them. |
| NFR-4 | **Security:** HTTPS everywhere outside the home network. Passwords hashed (ASP.NET Identity default, PBKDF2). Access tokens short-lived (15 min). Every inventory endpoint checks membership. Secrets only in server-side `.env` files, never in git. |
| NFR-5 | **Performance:** fridge view loads in under 1 second on 4G. Scans finish within 60 seconds or fail. |
| NFR-6 | **Reliability:** nightly database backup, 14 days kept. A restart loses nothing except scans in progress. |
| NFR-7 | **Logging:** structured logs to console and rolling files per service, 14 days kept. No receipt content in logs. |
| NFR-8 | **Maintainability:** strict TDD on the .NET services (see [08-testing.md](08-testing.md)). |
