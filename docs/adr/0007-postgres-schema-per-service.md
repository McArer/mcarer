# ADR-0007: One Postgres server, one schema per service

**Status:** Accepted · 2026-11-27

## Context
Each service should own its data, but running four database servers on a home server is wasteful.

## Decision
One Postgres 17 container per environment. Each service has its own schema and its own login, which can only use that schema. No cross-schema queries or foreign keys. Data from another service is fetched over HTTP.

## Alternatives
- **A database server per service:** cleanest isolation, four times the memory and backups.
- **One shared schema:** easy joins, but services stop being independent.

## Consequences
- One backup job and one container per environment.
- Moving a service to its own server later is a dump/restore of one schema.
- Joins across services (e.g. user names in a fridge's member list) are HTTP lookups. Fine at this scale.
