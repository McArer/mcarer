# 08 — Testing

## .NET services: strict TDD

Every behaviour in the backend starts as a failing test. This is a project rule (NFR-8).

**The cycle:** write one test for the next small behaviour → run it, watch it fail for the right reason → write the least code to pass → run all tests → refactor with tests green → commit. No production code without a failing test that needed it. Bug fixes start with a test that reproduces the bug.

**What counts as a behaviour:** an endpoint's response for a given input, a domain rule (FRIDGE-5 last owner), a mapping (Claude JSON → lines), a scheduler decision ("is this user due?"). Plain wiring with no logic (DI registration, `Program.cs`) is covered by the integration tests that boot the app, not by its own unit tests.

### Tools

| Tool | Use |
|---|---|
| **xUnit v3** | test framework |
| **Shouldly** | readable assertions (`result.Status.ShouldBe(ScanStatus.Completed)`) |
| **Testcontainers for .NET** (`Testcontainers.PostgreSql`) | real Postgres 17 in integration tests. No in-memory database, because Postgres features (`pg_trgm`, `xmin`, arrays, jsonb) matter |
| **WebApplicationFactory** | boots the real service in memory |
| **FakeTimeProvider** (`Microsoft.Extensions.TimeProvider.Testing`) | controls "now" |
| hand-written fakes | `FakeInventoryClient`, `FakePushSender`, `FakeReceiptParser`, `LogEmailSender`. No mocking library unless a fake gets painful |

### Test project layout (per service)

```
McArer.Inventory.Tests/
  Unit/         domain rules, builders, mappers. No I/O, milliseconds each
  Integration/  HTTP in → database out, through WebApplicationFactory
```

- One Postgres container per test **run** (an xUnit assembly fixture). Each test class gets a fresh database (created from a template, or reset with Respawn) so tests don't leak into each other.
- Auth in integration tests: `McArer.TestSupport` issues test JWTs with a test key pair, and the factory points the service at the test public key.
- Test names state the behaviour: `Last_owner_cannot_leave`, `Remove_partial_quantity_keeps_item`.

### Coverage

No percentage target (it's gameable). The rule is TDD itself. CI fails on any failing test or build warning.

## Frontend: tests where logic lives

TDD is **not** required on the frontend (author's decision). Tests are written for:

- **Logic modules** (Vitest): `lib/dates.ts` (status, suggestions, purchase-date shift), `lib/images.ts` (sizing math), review draft reducer, grouping/sorting of the fridge view, plural/i18n helpers.
- **A few component tests** (Testing Library) for the review screen and the item sheet's conflict (409) handling.
- End-to-end (Playwright) smoke tests are deferred to the backlog. Until then, M8's release check is a manual run of the same four flows: manual add, fake scan → review → confirm, joining by invite link, and removing an overdue item from Today.

## The receipt eval

Not a test suite. It's a manual tool for choosing the model and checking prompt changes against real receipts. See [04-services/receipt-processing.md](04-services/receipt-processing.md#receipt-eval).

## CI gates

See [06-infrastructure.md](06-infrastructure.md#cicd-github-actions). A PR can't merge into `develop` or `main` unless: .NET build has no warnings, all .NET tests pass, web lint + typecheck + Vitest + build pass.
