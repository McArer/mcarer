# ADR-0010: No opened/closed tracking

**Status:** Accepted · 2026-11-27

## Context
An early design gave each item two counts, closed and open, so opening a package could be tracked.

## Decision
Dropped. An item has one quantity and one expiry date. Users edit the date if opening something shortens it.

## Reasoning
Users would have to report every package they open. That's a chore with little payoff, and it's exactly the kind of upkeep that makes people stop using an app (see the anti-goals in [00-overview.md](../00-overview.md)).

## Consequences
A simpler model and UI. Can be revisited (backlog) if real use shows a need.
