# Receipt Processing service

Turns receipt photos into a draft list of shared-catalog products. Covers SCAN-1 to SCAN-10 and REVIEW-7 in [01-requirements.md](../01-requirements.md). Schema: `receipt` ([02-domain-model.md](../02-domain-model.md#receipt-schema)). Decision record: [ADR-0006](../adr/0006-receipt-parser-interface.md).

## Tech

- Official Anthropic C# SDK (NuGet `Anthropic`).
- In-process background queue: a bounded `System.Threading.Channels.Channel<ScanWork>` (capacity 20) read by a `BackgroundService` with 2 workers. Image bytes live only in the `ScanWork` object in memory.
- Typed `IInventoryClient` for the catalog and membership checks.

## Public endpoints (`/api/receipts`)

| Method | Path | Body → Response | Notes |
|---|---|---|---|
| POST | `/scans` | multipart: `inventoryId`, `images[]` (1–5) → 202 `{ scanId }` | checks membership (404 if not a member), daily limit (429 `DailyLimitReached`), file types/sizes (400). Queue full → 503, try again shortly |
| GET | `/scans/{id}` | → `{ id, status, errorCode?, items?: [{ productId, quantity, product: { nameHe, nameEn, groupKey, groupNameHe, groupNameEn, defaultShelfLifeDays } }] }` | own scans only (404 otherwise). The PWA polls this every 2 s |
| GET | `/scans?inventoryId=` | → own `Completed` (not confirmed, not expired) scans for that fridge | "you have an unreviewed receipt" banner (REVIEW-7) |
| POST | `/scans/{id}/confirmed` | → 204 | called by the PWA after Inventory accepted the batch |
| DELETE | `/scans/{id}` | → 204 | discard a draft |
| GET | `/scans/quota` | → `{ used, limit, resetsAt }` | |

**Daily limit day:** the limit counts scans since the user's local midnight. The PWA sends its IANA time zone in an `X-Time-Zone` header on `POST /scans` and `GET /scans/quota` (invalid or missing → `Asia/Jerusalem`).

Limits: Caddy caps the request body at 10 MB. Each image ≤ 3 MB (the PWA already shrinks to ~1.5 MB). Accepted types are checked by **content** (magic bytes), not just the declared type: JPEG, PNG, WebP.

## Processing pipeline

```
POST /scans
  → validate, check membership, count today's scans (SCAN-8)
  → insert scan (Pending), enqueue ScanWork { scanId, images }
  → 202
worker:
  → status Processing
  → catalog = catalogCache.Get()          // from Inventory, 10-min cache + ETag
  → result  = parser.ParseAsync(input, catalog, ct)   // 60 s timeout (NFR-5)
  → draft   = DraftBuilder.Build(result, catalog)
       drop ids not in catalog / inactive
       clamp quantity to 1..50
       merge duplicate products (sum quantities)
  → empty draft → Failed / NoItemsFound
  → else Completed with draft, tokens, model
  → ScanWork goes out of scope (images gone)
on startup: any Pending/Processing scan → Failed / Interrupted
hourly:     delete scans past expires_at
```

`DraftBuilder` is shared code, independent of the provider, and fully unit-tested. A future provider only has to produce raw matches.

## The parser interface

```csharp
public interface IReceiptParser
{
    Task<ReceiptParseResult> ParseAsync(
        ReceiptInput input,
        IReadOnlyList<CatalogProduct> catalog,
        CancellationToken ct);
}

public sealed record ReceiptInput(IReadOnlyList<ReceiptImage> Images);
public sealed record ReceiptImage(byte[] Data, string MediaType);

public sealed record ReceiptParseResult(
    IReadOnlyList<ParsedLine> Lines,
    ParserUsage Usage);
public sealed record ParsedLine(Guid ProductId, int Quantity);
public sealed record ParserUsage(string Provider, string Model, int? InputTokens, int? OutputTokens);
```

Implementations, chosen by `ReceiptParser:Provider` in config:

| Provider | Used in | What it does |
|---|---|---|
| `Fake` | Local (default), tests | returns a fixed result from a JSON fixture. No cost, no key needed |
| `Claude` | Develop, Prod | described below |
| `Ollama` (backlog) | — | a free local vision model served by Ollama over HTTP |

Parser errors are thrown as `ReceiptParserException(code)` with codes `Timeout`, `ProviderError`, `ParseFailed`. The worker turns them into the scan's `error_code`.

## Claude implementation

**Config** (`ReceiptParser:Claude`): `ApiKey` (env `ANTHROPIC_API_KEY`), `Model` (default `claude-opus-5-5`), `Effort` (default `medium`), `MaxTokens` (16000), `TimeoutSeconds` (55), `UsePromptCache` (default `false`, see cost below).

**Request shape:**

1. **System block 1: instructions** (static text in the repo, `Prompts/receipt-system.md`):
   - You get photos of one supermarket receipt (in order, they may overlap), in Hebrew, English or both.
   - Return only lines that are clearly one of the catalog products below. Skip anything else (non-food, totals, discounts, deposits, bags, unclear lines).
   - Israeli receipts abbreviate heavily ("גבינ צהוב 28% 200ג"). Use aliases, brand, size and price context to decide. When unsure between two sizes, choose the closer one; when unsure if it's in the catalog at all, skip it.
   - Quantity: use the line's count ("2 X 5.90" → 2). Weighed items (kg) → 1. If overlapping photos repeat a line, count it once.
2. **System block 2: the catalog**, one product per line, `index|nameHe|nameEn|aliases`, ordered by product key. Short integer **indexes instead of UUIDs** save tokens and avoid copying errors. The parser maps them back to ids. If `UsePromptCache` is on, this block carries `cache_control: ephemeral`. Its text only changes when the catalog changes, so the cache key stays stable.
3. **User message**: the images (base64 image blocks), then the text "Receipt photos 1–N, in order."
4. **Structured output** (`output_config.format`, JSON schema): `{ "items": [ { "index": int, "quantity": int } ] }`. No receipt text is echoed back, so nothing personal reaches our logs.
5. **Server-side refusal fallback** enabled (`fallbacks: "default"` with the `server-side-fallback-2026-07-01` beta), so a rare false-positive refusal doesn't fail the scan.

**Response handling:** check `stop_reason` first. `refusal` or `max_tokens` → `ProviderError`. Typed SDK exceptions: rate limit / 5xx / network → `ProviderError` (the SDK already retried twice), timeout → `Timeout`. JSON that fails the schema → `ParseFailed`. Log usage tokens, the model and the duration, never content.

### Cost (honest numbers)

Rough per-scan estimate with a 300-product catalog (~9k tokens), 3 photos (~7k tokens) and ~2k output tokens including thinking:

| Model | ≈ per scan | ≈ per month at 100 scans |
|---|---|---|
| `claude-opus-5-5` (default) | $0.10 | $10 |
| `claude-sonnet-5-5` | $0.05 | $5 |
| `claude-haiku-5-5` | $0.003 | $0.30 |

**About prompt caching:** the cache lives 5 minutes (1 hour at a higher write cost). Scans from a few households are spread over the day, so most requests would *pay* the 25% cache-write premium without a later hit. That's why `UsePromptCache` defaults to off. Turn it on if the logged usage shows scans clustering. Either way, the cost per scan is low because there is one call per scan.

**Choosing the model is the author's call.** The model is a config value. The repo includes a small **receipt eval** (below) to compare Opus, Sonnet and Haiku on real receipts before deciding. Also set a monthly **spend limit in the Anthropic Console** as a hard cap on top of SCAN-8.

### Receipt eval

`tests/McArer.Receipts.Eval`, a console app, **not run in CI** (it costs money):

- `eval/receipts/*.jpg|txt` + `*.expected.json` (expected product keys and quantities). The author collects 15–20 real receipts. Receipts are personal, so this folder is **git-ignored**; only the tool is committed.
- Runs the `Claude` parser with a given model and effort, and prints precision/recall on products, quantity accuracy, cost and time per receipt.
- Used to pick the default model and to check prompt changes.

## Tests (TDD, see [08-testing.md](../08-testing.md))

Unit:
- `DraftBuilder`: unknown ids dropped, inactive dropped, quantities clamped, duplicates merged, empty → NoItemsFound
- catalog prompt rendering: stable order, index ↔ id mapping round-trips
- Claude response mapping: valid JSON → lines, out-of-range index dropped, `refusal`/`max_tokens` → `ProviderError`, invalid JSON → `ParseFailed` (with a fake HTTP handler, no real calls)
- image validation by magic bytes

Integration (WebApplicationFactory + Testcontainers, `Fake` parser, fake `IInventoryClient`):
- POST → 202 → poll → Completed with the fixture draft
- non-member → 404. 21st scan of the day → 429. Wrong file type → 400. 6 images → 400
- someone else's scan → 404
- restart recovery: a `Processing` row at startup becomes `Failed/Interrupted`
- expired scans are cleaned up (with `FakeTimeProvider`)
