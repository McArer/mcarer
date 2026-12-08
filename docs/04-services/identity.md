# Identity service

Accounts, login, tokens and password reset. Covers AUTH-1 to AUTH-10 in [01-requirements.md](../01-requirements.md). Schema: `identity` ([02-domain-model.md](../02-domain-model.md#identity-schema)). Token design: [ADR-0008](../adr/0008-identity-jwt-rs256.md).

## Tech

- ASP.NET Core Identity (`AddIdentityCore<User>` + EF Core stores). Only the user manager, password hasher and token providers. No cookie auth, no Razor UI.
- Our own small token service for JWT access tokens + refresh token rotation.
- Login limit: Identity's built-in lockout. Forgot-password limits: `System.Threading.RateLimiting` (`PartitionedRateLimiter`).
- Email: `IEmailSender` with two implementations, `ResendEmailSender` (HTTP call to Resend's API, free tier 3,000/month) and `LogEmailSender` (writes the email to the log, for Local and tests). Chosen by config `Email:Provider` (`Log` or `Resend`, case-insensitive; anything else fails startup, and `Log` fails startup in Production). Resend needs `Email:Resend:ApiKey` and `Email:From`; reset links use `App:BaseUrl`, which must be set (empty fails startup). Resend with an empty `Email:Resend:ApiKey` or `Email:From` only logs a startup warning.

## Public endpoints (`/api/identity`)

| Method | Path | Auth | Body → Response | Notes |
|---|---|---|---|---|
| POST | `/auth/register` | — | `{ email, password, displayName }` → `{ accessToken, user }` + refresh cookie | 409 if email taken (also when two requests race). Password 8-128 characters. Any email character is allowed in the user name (`AllowedUserNameCharacters` is empty) |
| POST | `/auth/login` | — | `{ email, password }` → `{ accessToken, user }` + refresh cookie | 401 on bad credentials (same message for unknown email and wrong password). Rate limit AUTH-9 → 429 |
| POST | `/auth/refresh` | cookie | → `{ accessToken, user }` + new cookie | rotates; reuse of an old token revokes the family → 401 (cookie cleared). Reuse within 30 s → 401 `RefreshRace`, cookie untouched |
| POST | `/auth/logout` | cookie | → 204 | revokes this token family, clears cookie. Always 204, also without or with an unknown cookie |
| POST | `/auth/forgot-password` | — | `{ email }` → 202 always | sends the email only if the account exists. Rate limit: 3 per email per hour, 20 per IP per hour |
| POST | `/auth/reset-password` | — | `{ email, token, newPassword }` → 204 | revokes all refresh tokens of the user (AUTH-6) |
| GET | `/me` | JWT | → `{ id, email, displayName }` | |
| PATCH | `/me` | JWT | `{ displayName }` → user | same 1–50 trimmed rule as register |
| POST | `/me/password` | JWT | `{ currentPassword, newPassword }` → `{ accessToken, user }` + new refresh cookie | revokes every refresh family, then starts a new one for this device. Wrong current password → 400 `WrongPassword`, counted toward lockout (locked → 429). Updates the security stamp, so outstanding reset links die |

The refresh cookie is `mcarer_rt`, `HttpOnly; Secure; SameSite=Strict; Path=/api/identity/auth; Max-Age=30d`. The path comes from config `Auth:CookiePath`. Browsers do not send the cookie to `/me/password` (outside that path), so the endpoint cannot tell which session is current. It revokes all of them and sets a fresh cookie in its response instead of keeping the current family.

## Internal endpoints (`/internal`, `X-Internal-Key` required)

| Method | Path | Response |
|---|---|---|
| POST | `/internal/users/lookup` | `{ ids: [...] }` → `[{ id, displayName }]` (unknown ids omitted, shown as "Deleted user" by the caller) |

## Password reset email

- Link: `https://app.<domain>/reset-password?email=<email>&token=<urlencoded token>`.
- Token: `UserManager.GeneratePasswordResetTokenAsync`, provider lifespan 1 hour.
- Language: from the request's `Accept-Language` (Hebrew or English template, plain text + simple HTML).
- Sender: `McArer <noreply@<domain>>` (the domain must be verified in Resend, a DNS record set once in Cloudflare).

## Token details

- **Signing:** RS256 with a 2048-bit key. PEM files mounted at `/keys/jwt-private.pem` (Identity only) and `/keys/jwt-public.pem` (all services). Generated once per environment with `openssl`. Instructions in [06-infrastructure.md](../06-infrastructure.md#secrets).
- **Refresh rotation:** on refresh, look up the hash. If revoked, or replaced more than 30 seconds ago, revoke the whole family and return 401. Otherwise mark it replaced and issue a new token in the same family, with a new 30-day expiry (so "30 days of inactivity").
- **Two tabs refreshing at once:** both send the same cookie. The second request finds a token replaced less than 30 seconds ago. It gets 401 `RefreshRace` without revoking anything. By then the browser holds the new cookie, so the PWA retries the refresh on `RefreshRace`, up to 4 times after 250, 500, 1000 and 2000 ms (about 3.75 s).
- **Login limit (AUTH-9):** Identity's built-in lockout, `MaxFailedAccessAttempts = 10` and `DefaultLockoutTimeSpan = 15 min`. A locked account gets 429. The check runs before the password is verified, so the 11th attempt gets 429 even with the right password. Unknown emails get the normal 401 (a dummy hash keeps timing similar). Lockout times use the wall clock, not `TimeProvider`.
- **Cleanup:** `RefreshTokenCleanup`, a background service, deletes expired refresh tokens every 24 hours.

## Behind the proxy

Rate limiting by IP needs the real client IP. Cloudflare sends `CF-Connecting-IP`. The Caddyfile's global `servers { trusted_proxies static private_ranges; client_ip_headers CF-Connecting-IP }` makes Caddy take the client IP from that header, and Caddy passes it on with `header_up X-Forwarded-For {client_ip}`. Identity uses `UseForwardedHeaders` (X-Forwarded-For), trusting only private network ranges (the Docker network).

**Forgot-password limits:** 20 per IP per hour → 429. 3 per email per hour → still 202, but no email is sent, so the limit doesn't reveal whether the account exists. Both are in-memory `PartitionedRateLimiter`s (one Identity instance, so that's enough).

## Tests (TDD, see [08-testing.md](../08-testing.md))

Unit:
- token service: claims, expiry, signature validates with the public key
- refresh rotation: normal rotate, reuse detection revokes family, expired token rejected

Integration (WebApplicationFactory + Testcontainers Postgres):
- register → login → refresh → logout happy path
- duplicate email, weak password, bad login message is identical for unknown email and wrong password
- forgot-password returns 202 for unknown email and sends nothing; for a known email `LogEmailSender` captures a link; reset works once, second use fails, old refresh tokens are dead
- rate limits return 429
- internal endpoints reject a missing or wrong `X-Internal-Key`
