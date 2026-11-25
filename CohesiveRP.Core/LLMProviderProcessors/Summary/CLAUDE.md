# LLMProviderProcessors/Summary

The **generation and storage half** of the memory pyramid. `Services/Summary/SummaryService` decides *when* a summary query is queued (see `../../Services/CLAUDE.md`); the processors here apply the LLM result to storage. Prompt inputs come from `PromptContext/Builders` (`LastXMessagesToSummarize`, `OverflowingSummariesToSummarize`, tier readers: see `../../PromptContext/Builders/CLAUDE.md`). Storage: `CohesiveRP.Storage/DataAccessLayer/Summary` (`SummaryDbModel`, one row per chat, tiers as JSON lists) and `Settings/Summary`.

## Why summaries exist
Chats outgrow the context window. Raw history is compressed in tiers so the main prompt carries: a raw tail, then progressively coarser memory. Newer = more detail, older = fading.
```
hot messages ─short─▶ ShortTerm ─medium─▶ MediumTerm ─long─▶ LongTerm ─extra─▶ ExtraTerm ─overflow─▶ OverflowTerm (single, rewritten)
```
Each merge **consumes** lower-tier entries (deleted after the merged entry exists) so memory never duplicates itself in the prompt.

## The three processors
| Processor | Tags | Job |
|---|---|---|
| `ShortSummaryLLMQueryProcessor` | `shortSummary` | Turns a chunk of raw messages into one short entry, then flags those messages `Summarized`. |
| `SummaryMergerLLMQueryProcessor` | `mediumSummary`, `longSummary`, `extraSummary`, `overflowSummary` | Merges entries of tier N into one entry of tier N+1, deletes the sources. Overflow is special: it **replaces** the single existing overflow entry. |
| `RelevantSummariesLLMQueryProcessor` | `relevantSummaries` | Not a tier. Asks the model which parts of all tiers matter for the *current scene* and stores the filtered text on the summary row. |

All follow the standard `LLMQueryProcessor` contract (see `../CLAUDE.md`): base call fails or a malformed response means re-queue (`Pending`, `Content=null`, `RetryCount++`).

### Data flow details to preserve
- **Which messages/entries were summarized** travels through `ShareableContextLink`, not the DB: the builder lists the message ids or entry ids it put in the prompt, and the processor reads that same list afterwards. The merger casts `Value` to `string[]` of `SummaryEntryId`. Prompt and application must always agree on the set, otherwise entries are deleted that the model never saw. If you change how a builder selects entries, change nothing in the processor, but keep the link value truthful.
- **`MessageIdTracker`** on a new entry = the query's `LinkedId`. Only short summaries set `LinkedId` (the last message of the chunk); merged entries inherit none.
- **Raw tail protection**: the short trigger skips the newest `NbRawMessagesToKeepInContext` unsummarized messages, and `LastUnsummarizedMessages`/`LastXMessages` show that tail raw. This also protects swipes: a swipe deletes the newest AI message, which is never summarized yet. Keep tail size >= anything swipe/edit can remove.
- **Content cleaning**: model output goes through `ChatMessageParserUtils.ParseMessage` before storing (strips wrappers/thinking noise).

## Relevant summaries (the "focus" optimisation)
Purpose: instead of injecting every tier, a pre-pass filters memory to what the current scene needs, shrinking the prompt.
- Queued BEFORE main (Highest priority, no deps; `reflection` waits for it, and `main` waits for it).
- Response schema: `LLMRelevantSummariesResponseDto` with `shortTermSummaries`, `mediumTermSummaries`, `longTermSummaries`, `veryLongTermSummaries` (strict JSON schema from `StrictJsonSchemaGenerator`; preset: `RelevantSummariesCompletionPresetInjector`, 8192 max tokens).
- The processor concatenates them into XML-ish sections and writes `SummaryDbModel.RelevantSummaryInformationFromMostRecentStoryContext`.
- **Effect on builders**: when that field is non-empty, every tier reader (`SummaryShort/Medium/Long/ExtraTerm`) returns null and `RelevantComputedSummariesOnly` renders the blob instead. When empty, readers inject the full tiers. So the blob is an all-or-nothing override: it must be exhaustive for anything the main prompt needs.
- `SummaryService.FlushComputedSummaryAsync` nulls the blob after each main so stale relevance is not reused, **but does not call `UpdateSummaryAsync`**; persistence only happens if something else later saves that tracked entity. Treat the flush as unreliable until fixed.

## Scheduling rules (in `SummaryService`, listed here because they shape what these processors face)
- Short trigger: unsummarized hot messages >= `NbRawMessagesToKeepInContext + Short.NbMessageInChunk` (seeded defaults: 10 + 3). Takes the oldest chunk beyond the reserved tail.
- Higher tiers trigger on the *token count of the lower tier* vs a threshold read from the lower tier's settings block (`Short.MaxShortTermSummaryTokens`, `Medium/Long/Extra.MaxTotalSummariesTokens`). How much gets merged per query is a separate knob in the merge builder (`<Tier>.SummarizeLastXTokens`). Two different settings: "when do we merge" vs "how much".
- At most one query per tag per evaluation pass; priorities Low (short) and VeryLow (others), each depends on `main`, tracker, skill checks, reflection and the lower summary tags, so summaries never delay a reply and run serially up the pyramid.
- `EvaluateSummaryAsync` runs after the user message is added and after each main completes.

## Known bugs and rough edges (documented, not fixed)
1. **Relevant summaries mix-up**: the "very long" section is filled from `responseDto.LongTermSummaries` instead of `VeryLongTermSummaries`, so the model's very-long selection is dropped and long is duplicated.
2. **Merger first guard falls through**: in `SummaryMergerLLMQueryProcessor.ProcessCompletedQueryAsync` the `messages.Length != 1` branch re-queues but has no `return false`, then continues into `ExecuteCompletingProcess` (which has its own check). Result is correct by luck; keep both checks or add the return.
3. **Non-atomic merge**: tier N+1 entry is added, *then* sources deleted. If the delete fails the processor returns false without a terminal status, a retry can create a second merged entry covering the same sources (duplicated memory in the prompt).
4. **Non-atomic short summary**: the short entry is stored *before* messages are flagged `Summarized`. If flagging fails the query goes `Error`, the messages stay unsummarized, and the next evaluation summarizes the same chunk again (duplicate short entry).
5. **Evaluation race**: `EvaluateSummaryAsync` is fire-and-forget from two places and checks "already pending?" on a snapshot, so two near-simultaneous calls can queue the same tier twice.
6. **Overflow is write-only for prompts**: I found no builder in `Core` that injects `OverflowTermSummaries` into the main prompt (only the merge builder reads it). Either an overflow reader is missing or that tier is intentionally just retained. Verify intent before building on it. `MaxOverflowSummaryTokens` appears to have no consumer.
7. `Settings/Summary/SummaryConfig.cs` (`SummarizeLastXMessages`, ...) looks like a legacy class superseded by `ShortSummaryConfig`/`ExtensibleSummaryConfig`.
8. Seeded settings use `NbRawMessagesToKeepInContext = 10` while the class default is 5. Existing databases keep whatever was seeded.
9. The summary tags list `sceneAnalyze` (legacy, never queued) in `DependenciesTags`: harmless.

## Editing guide
- **Add a tier**: new `BackgroundQuerySystemTags` value; list in `SummaryDbModel` + DAL add/delete methods + `StorageService`; settings block (UI Settings tab too); `Evaluate<Tier>` in `SummaryService`; case in the merge builder AND in both `switch` statements of `SummaryMergerLLMQueryProcessor`; reader builder + `PromptContextFormatTag` + factory entries; `LLMProviderQueryerFactory` and `PromptContextBuilderFactory` mappings; add the tag to later tiers' `DependenciesTags`; extend `LLMRelevantSummariesResponseDto` and its preset. `docs/ADDING-A-PIPELINE-STEP.md` has the general checklist.
- **Changing summary prompts**: they live in presets (Default summary presets in `Storage/DataAccessLayer/ChatCompletionPresets/Injectors`), not here. Existing users keep their seeded presets, since seeding only fills empty tables.
- **Idempotency**: merges and short summaries are re-run after crashes (`BackgroundQueries` startup repair). When fixing bugs 3 and 4, make "apply" safe to repeat (check for an existing entry covering the same source ids, or flag messages first).
- Token counting uses `Common/Utils/TokensUtils`, an estimate, so thresholds are approximate.
