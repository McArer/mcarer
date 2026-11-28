# ADR-0006: Claude vision behind `IReceiptParser`, catalog sent in the prompt

**Status:** Accepted · 2026-11-27 (model choice to be confirmed in M6)

## Context
Receipts are abbreviated, in Hebrew and/or English, from any store, and carry no expiry dates. Plain OCR can't turn an abbreviated line like "yellow chs 28% 200g" into a catalog product. Only products in the shared catalog should be kept. The author wants to be able to swap in a free local model later.

## Decision
- A provider-neutral `IReceiptParser` interface. v1 implementations: `Fake` (local/tests) and `Claude` (official C# SDK). Selected by config.
- **Matching approach A:** the whole active shared catalog goes into the system prompt as compact indexed lines. Claude returns `{ index, quantity }` pairs with structured output. Shared code validates, clamps and merges.
- Model and effort are config values. Default `claude-opus-5-5`, effort `medium`, to be confirmed or changed with the receipt eval in M6.

## Alternatives
- **B: Claude extracts names, Postgres matches them with fuzzy search.** Scales to huge catalogs, but misses more on Hebrew abbreviations. Kept in the backlog for when the catalog grows past a few thousand products.
- **OCR (Tesseract) + rules:** cheap, but can't understand abbreviations.

## Consequences
- Accurate matching with one call per scan. Cost estimate: ~$0.10 per scan on Opus 5.5, ~$0.05 on Sonnet 5.5, ~$0.003 on Haiku 5.5. Capped by 20 scans/user/day and a Console spend limit.
- Prompt caching is supported but **off by default**: with sporadic scans, the cache (5-minute life) would mostly cost the write premium without being reused.
- The prompt grows with the catalog. Fine up to a few thousand products.
