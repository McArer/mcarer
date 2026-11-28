# ADR-0002: All four services in .NET

**Status:** Accepted · 2026-11-27

## Context
Identity and Inventory were always going to be ASP.NET Core. The question was whether Receipt Processing (AI calls) and Notifications (a daily job + push) fit better elsewhere, e.g. Python for AI.

## Decision
All four services are ASP.NET Core on .NET 10 (LTS), Minimal APIs, EF Core.

## Alternatives
- **Receipt Processing in Python (FastAPI).** Would show off a second language and fits AI tooling. But calling Claude is an HTTP call that the official C# SDK handles fine. A future local model would run in Ollama, which is also just HTTP. Python would mean a second toolchain, tests outside the TDD rule, and duplicated JWT/logging setup.
- **Notifications in Node.** No advantage: Web Push and a timer are well supported in .NET.

## Consequences
- One language, one test stack (xUnit + Testcontainers), strict TDD on all services, a shared defaults library.
- Swapping AI providers is done through `IReceiptParser` ([ADR-0006](0006-receipt-parser-interface.md)), not by changing languages.
