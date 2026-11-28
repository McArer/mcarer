# ADR-0003: PWA instead of React Native / Expo

**Status:** Accepted · 2026-11-27

## Context
The app must work on phones with a camera and push notifications, and also on a PC. Expo was the first choice for good iPhone support. But on iPhone, push notifications and installing outside the App Store (TestFlight) both require the paid Apple Developer Program ($99/year), which doesn't fit the zero-budget goal.

## Decision
A React + TypeScript **Progressive Web App** (Vite, vite-plugin-pwa), installable on Android, iPhone and desktop.

## Alternatives
- **Expo without an Apple account:** Android works fully. iPhone only with 7-day sideloaded builds and no push. PC only through Expo's web target, which is weaker than plain React.
- **Expo with the Apple account:** best iPhone experience, but $99/year plus app-store work.

## Consequences
- Works everywhere from one codebase, deploys instantly (no store review).
- iPhone push works **only** once the user adds the app to the home screen (iOS 16.4+). The app shows a one-time install guide. It's less reliable than Android push.
- The camera is used through the file input (opens the native camera). No live viewfinder, which isn't needed for receipts.
- If native apps are ever wanted, Capacitor can wrap this same app (backlog).
