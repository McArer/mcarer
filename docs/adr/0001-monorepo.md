# ADR-0001: One repository for everything

**Status:** Accepted · 2026-11-27

## Context
The author usually keeps one repo per project. McArer has four services, a PWA, a catalog file, deployment files and shared docs, all built and changed by one person.

## Decision
A single repo, `McArer/mcarer`, with `src/`, `tests/`, `web/`, `deploy/`, `catalog/` and `docs/`.

## Alternatives
- **One repo per service.** Looks more like a "microservice" setup, but every change that crosses services becomes several PRs, the shared defaults library would need to be published as a package, and docs and compose files have no obvious home.

## Consequences
- One CI setup, one compose file, docs next to the code, atomic cross-service changes.
- Services must still stay independent: no project references between services, only to `McArer.ServiceDefaults`. A test in CI fails if one service project references another.
- Images are still built and deployed per service.
