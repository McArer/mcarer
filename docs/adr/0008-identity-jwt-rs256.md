# ADR-0008: ASP.NET Identity + our own RS256 JWTs

**Status:** Accepted · 2026-11-27

## Context
Email + password login, password reset, and four services that must all check who the caller is. The author asked for the option with the least work.

## Decision
The Identity service uses ASP.NET Core Identity for users, password hashing and reset tokens, and issues its own JWT access tokens (15 min, RS256) plus rotating refresh tokens in an HttpOnly cookie. Other services validate tokens with the public key file. No network call is needed.

## Alternatives
- **Keycloak / Auth0 / Clerk:** less auth code, but Keycloak is a heavy container to run and configure, and hosted ones add an outside dependency and possibly cost.
- **HS256 shared secret:** equally easy, but every service could mint tokens. With RS256 only Identity holds the private key.
- **Identity's built-in bearer tokens (`MapIdentityApi`):** opaque tokens that only the issuing app can read. Other services couldn't validate them.

## Consequences
- A small amount of token code to own (issuing, rotation, reuse detection), covered by tests.
- Revoking an access token isn't possible. It just expires within 15 minutes. Acceptable.
