# ADR-0005: Caddy reverse proxy, no API gateway

**Status:** Accepted · 2026-11-27

## Context
The PWA needs one origin for the app and all APIs (so the refresh cookie and same-origin calls work), and `/internal/*` must not be reachable from outside. YARP was proposed and rejected: it ties the edge to .NET, and gateway features (aggregation, central auth) aren't needed yet.

## Decision
**Caddy** serves the built PWA and routes `/api/<service>/*` to each service by path, strips the prefix, blocks `/internal/*`, and limits request body size. Each service validates JWTs itself.

## Alternatives
- **YARP gateway:** .NET-only, more code to own.
- **nginx:** works the same, but Caddy's config is shorter.
- **No proxy, each service exposed on its own hostname:** CORS everywhere, cookies across subdomains, more tunnel config.

## Consequences
- Language-agnostic: any future service is one more `handle_path` line.
- No central place for auth or rate limits. Each service does its own, via the shared defaults library.
