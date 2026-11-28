# 03 — Architecture

## System diagram

```mermaid
flowchart LR
    subgraph Phone/PC
        PWA[McArer PWA<br/>React + TS<br/>service worker]
    end
    PWA -- HTTPS --> CF[Cloudflare edge<br/>TLS]
    CF -- Tunnel --> CFD[cloudflared]
    subgraph Home server - Docker Compose
        CFD --> CADDY[Caddy<br/>static files + path routing]
        CADDY -- /api/identity --> ID[Identity]
        CADDY -- /api/inventory --> INV[Inventory]
        CADDY -- /api/receipts --> RCP[Receipt Processing]
        CADDY -- /api/notifications --> NOT[Notifications]
        ID & INV & RCP & NOT --> PG[(PostgreSQL<br/>schema per service)]
        RCP -. internal HTTP .-> INV
        NOT -. internal HTTP .-> INV
        INV -. internal HTTP .-> ID
    end
    RCP -- HTTPS --> CLAUDE[Claude API]
    NOT -- Web Push --> PUSH[Browser push services<br/>FCM / Apple / Mozilla]
    ID -- HTTPS --> MAIL[Resend email API]
    PUSH --> PWA
```

## Services

Four ASP.NET Core services ([ADR-0002](adr/0002-all-dotnet-services.md)). Each is one deployable, owns one schema, and can be tested alone.

| Service | Owns | Public API (via Caddy) | Calls |
|---|---|---|---|
| [Identity](04-services/identity.md) | users, login, tokens, password reset | `/api/identity/*` | Resend |
| [Inventory](04-services/inventory.md) | fridges, members, invites, catalogs, items, Today | `/api/inventory/*` | Identity (internal) |
| [Receipt Processing](04-services/receipt-processing.md) | scans | `/api/receipts/*` | Inventory (internal), Claude |
| [Notifications](04-services/notifications.md) | push subscriptions, preferences, daily job | `/api/notifications/*` | Inventory (internal), push services |

**Why these boundaries:** each one is a different kind of work. Identity is security-sensitive and rarely changes. Inventory is the core data. Receipt Processing is slow, costs money and talks to an external AI. Notifications is a background job. Merging any two would mix concerns that change for different reasons.

## Communication

**HTTP only, no message broker** ([ADR-0004](adr/0004-http-only.md)). There are two kinds of call:

1. **Public:** PWA → Caddy → service, authenticated with the user's JWT.
2. **Internal:** service → service on the Docker network, under the `/internal/*` path, authenticated with a shared internal API key in the `X-Internal-Key` header. Caddy **never** routes `/internal/*` (it returns 404), so these endpoints can't be reached from outside.

Internal calls used:

| Caller → callee | Endpoint | Why |
|---|---|---|
| Inventory → Identity | `POST /internal/users/lookup` (ids → display names) | member lists |
| Receipt → Inventory | `GET /internal/catalog/shared` | catalog for the AI prompt (cached 10 min) |
| Receipt → Inventory | `GET /internal/inventories/{id}/members/{userId}` | check the scanner is a member of the fridge |
| Notifications → Inventory | `POST /internal/due-summary` | per-fridge counts for a batch of users and their local dates |

Typed `HttpClient`s with the standard resilience handler (`Microsoft.Extensions.Http.Resilience`: retry + timeout). Each client sits behind an interface (`IInventoryClient`, …) so tests replace it with a fake.

**Why there is no gateway** ([ADR-0005](adr/0005-caddy-no-gateway.md)): Caddy does what's needed (path routing, serving the PWA's static files, blocking `/internal`, body size limits) and doesn't care what language a service is in. Each service validates JWTs itself.

## Authentication and authorization

([ADR-0008](adr/0008-identity-jwt-rs256.md))

- **Identity issues JWT access tokens** signed with **RS256**. Lifetime 15 minutes. Claims: `sub` (user id), `name` (display name), `iat`, `exp`, `iss=mcarer-identity`, `aud=mcarer`.
- The **private key** is mounted only into Identity. The **public key** is mounted into all four services, which validate tokens with the standard `JwtBearer` handler and no network call.
- **Refresh tokens** are random 32-byte strings in an `HttpOnly; Secure; SameSite=Strict` cookie scoped to `/api/identity/auth`. They rotate on every use. Reusing a rotated token revokes its whole family (theft detection).
- The PWA keeps the access token **in memory only** (Zustand). On load or a 401 it calls `/api/identity/auth/refresh`.
- **Authorization is per fridge in Inventory**: every `/inventories/{id}/...` endpoint loads the caller's membership and checks the role (FRIDGE-3/4). This lives in one endpoint filter, not repeated per endpoint.

Because the app, the API and the cookie are all on the same origin (`app.<domain>`), there is no CORS setup in production. CSRF risk is limited because the refresh cookie is `SameSite=Strict` and every other call needs the bearer token.

## Key flows

### Receipt scan → review → confirm

```mermaid
sequenceDiagram
    participant U as PWA
    participant R as Receipt Processing
    participant I as Inventory
    participant C as Claude API
    U->>R: POST /scans (fridgeId, images or text)
    R->>I: membership check (internal)
    R->>R: daily limit check (SCAN-8), insert scan Pending
    R-->>U: 202 { scanId }
    R->>R: background worker picks scan
    R->>I: GET shared catalog (cached)
    R->>C: images + catalog in system prompt → structured JSON
    C-->>R: [{ productId, quantity }]
    R->>R: validate ids, merge duplicates, save draft, status Completed
    loop every 2s, up to 90s
        U->>R: GET /scans/{id}
    end
    R-->>U: draft items + product details + shelf life
    U->>U: user reviews (purchase date, dates, quantities, manual adds)
    U->>I: POST /inventories/{id}/items/batch (source=Receipt, scanId)
    I-->>U: 201
    U->>R: POST /scans/{id}/confirmed
```

The draft holds catalog ids only. The PWA computes the suggested dates (purchase date + shelf life) so changing the purchase date (REVIEW-2) needs no server round trip. Inventory has the final say on what's saved. Marking the scan confirmed is only for the UI ("no pending drafts"). If it fails, nothing breaks; the scan just expires.

### Daily notification

```mermaid
sequenceDiagram
    participant N as Notifications (timer, every minute)
    participant I as Inventory
    participant P as Push service
    N->>N: find users whose local send_time has passed today<br/>and who have no daily_runs row for their local date
    N->>I: POST /internal/due-summary [{userId, localDate}...]
    I-->>N: per user, per fridge: dueToday, overdue, dueTomorrow
    N->>N: sum up across fridges
    alt dueToday + overdue > 0
        N->>P: Web Push to each subscription
        N->>N: daily_runs = Sent (delete subscriptions that got 404/410)
    else
        N->>N: daily_runs = NothingDue
    end
```

Inserting the `daily_runs` row **before** sending, inside a transaction keyed on `(user_id, local_date)`, makes double-sends impossible (NOTIF-7). The cost: a crash between insert and send means one missed notification that day. That's acceptable; double nagging is worse (see anti-goals in [00-overview.md](00-overview.md)).

### Joining by invite link

1. Owner taps "Invite" → `POST /inventories/{id}/invites` → gets `https://app.<domain>/join/<token>` and shares it (Web Share API, falls back to copy).
2. Friend opens the link → the PWA route `/join/:token` → if logged out, stores the token and goes to login/register, then returns.
3. PWA calls `POST /invites/{token}/accept` → Inventory hashes the token, checks it's not expired or revoked, adds an Editor membership.

## Cross-cutting conventions

These live once in a small shared project `src/shared/McArer.ServiceDefaults` that every service references:

- **Errors:** RFC 9457 Problem Details everywhere (`AddProblemDetails`). Validation errors → 400 with field errors. Membership missing → 404 (don't reveal that a fridge exists). Role too low → 403. Concurrency conflict → 409 with the current version in the body.
- **Validation:** FluentValidation, run by an endpoint filter.
- **Logging:** Serilog to console + rolling daily files (`/logs/<service>-.log`, 14 files kept), JSON format, with a request id. Receipt content and tokens are never logged.
- **Health:** `GET /health` (process up) and `GET /health/ready` (database reachable), used by Docker Compose health checks.
- **Time:** inject `TimeProvider` everywhere. Never call `DateTime.UtcNow` directly (tests control time).
- **Config:** `appsettings.json` + environment variables (`.env` per environment on the server). Options classes validated on startup (`ValidateOnStart`).
- **OpenAPI:** built-in `Microsoft.AspNetCore.OpenApi`. The document is served in Develop only and used to generate frontend types (see [05-frontend.md](05-frontend.md)).
- **Migrations:** EF Core migrations per service, applied at startup by the service itself (single instance per environment, so no race).

## What changes if this grows

Not for v1, just to show the path is open. Each item is in [backlog.md](backlog.md):

- The daily job's fan-out to Inventory becomes events → add a broker (RabbitMQ) then.
- Many users → move to cloud hosting, a managed Postgres, maybe a gateway.
- More inventory kinds → `IInventoryKindPolicy` implementations.
