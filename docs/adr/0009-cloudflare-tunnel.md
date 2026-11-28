# ADR-0009: Home server exposed with Cloudflare Tunnel

**Status:** Accepted · 2026-11-27

## Context
The app runs on a home server. Phones on mobile networks need to reach it over HTTPS (required for service workers and push). Many Israeli ISPs use carrier-grade NAT, which makes port forwarding unreliable or impossible.

## Decision
Buy a domain (~$10/year, Cloudflare Registrar) and run `cloudflared` on the server. Cloudflare provides TLS and routes `app.<domain>` and `dev.<domain>` through the outbound tunnel.

## Alternatives
- **Port forwarding + DuckDNS + Caddy's automatic HTTPS:** free, but fails behind carrier-grade NAT and exposes the home IP.
- **Tailscale:** every user would have to install and join it. Not acceptable for friends.

## Consequences
- No open ports and no exposed home IP. Works regardless of ISP.
- Traffic passes through Cloudflare (it can see the decrypted traffic). Accepted.
- Free plan upload limit (100 MB) is far above our 10 MB scans.
