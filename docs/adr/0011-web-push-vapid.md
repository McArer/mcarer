# ADR-0011: Standard Web Push with VAPID

**Status:** Accepted · 2026-11-27

## Context
The PWA needs a daily push notification on Android, iPhone (installed PWA) and desktop.

## Decision
Use the standard Web Push protocol with VAPID keys, sent directly from the Notifications service (`Lib.Net.Http.WebPush`). The browser's own push service delivers it.

## Alternatives
- **Firebase Cloud Messaging SDK:** a Google account and SDK on top of the same thing, no gain for a PWA.
- **OneSignal and similar:** a third party holding user devices, free tiers with limits.

## Consequences
- No accounts, no fees, no extra SDK in the client.
- Each environment needs its own VAPID key pair. Changing keys invalidates all subscriptions (users re-enable).
