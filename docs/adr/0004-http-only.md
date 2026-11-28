# ADR-0004: HTTP between services, no message broker

**Status:** Accepted · 2026-11-27

## Context
Services need a few things from each other: catalog for receipts, due counts for notifications, user names for inventory. A broker (RabbitMQ + MassTransit) was considered for events like "receipt parsed".

## Decision
Synchronous HTTP only, on internal endpoints (`/internal/*`) protected by a shared API key and never routed by Caddy.

## Alternatives
- **RabbitMQ + MassTransit:** decoupled, retries built in, good portfolio value. But one more container to run and learn, and at this scale no flow needs it. The one async flow (receipt scans) runs in an in-process queue.

## Consequences
- Simple to run and debug. Calls are few and small.
- If Inventory is down, notifications and scans fail until it's back. The daily job retries within its catch-up window. That's acceptable.
- To be re-examined when the app grows (backlog).
