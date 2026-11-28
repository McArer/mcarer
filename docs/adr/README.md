# Architecture Decision Records

One short record per decision that shaped the project: the context, what was decided, what else was considered, and the consequences. A decision that changes later gets a new ADR that supersedes the old one. Old ADRs are not edited.

| # | Decision | Status |
|---|---|---|
| [0001](0001-monorepo.md) | One repository for everything | Accepted |
| [0002](0002-all-dotnet-services.md) | All four services in .NET | Accepted |
| [0003](0003-pwa-over-expo.md) | PWA instead of React Native / Expo | Accepted |
| [0004](0004-http-only.md) | HTTP between services, no message broker | Accepted |
| [0005](0005-caddy-no-gateway.md) | Caddy reverse proxy, no API gateway | Accepted |
| [0006](0006-receipt-parser-interface.md) | Claude vision behind `IReceiptParser`, catalog sent in the prompt | Accepted |
| [0007](0007-postgres-schema-per-service.md) | One Postgres server, one schema per service | Accepted |
| [0008](0008-identity-jwt-rs256.md) | ASP.NET Identity + our own RS256 JWTs | Accepted |
| [0009](0009-cloudflare-tunnel.md) | Home server exposed with Cloudflare Tunnel | Accepted |
| [0010](0010-no-open-closed-tracking.md) | No opened/closed tracking | Accepted |
| [0011](0011-web-push-vapid.md) | Standard Web Push with VAPID | Accepted |

Template for new records: copy any file and keep the headings.
