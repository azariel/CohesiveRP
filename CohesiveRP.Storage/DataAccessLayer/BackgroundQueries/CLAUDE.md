# DataAccessLayer/BackgroundQueries

Persistent **work queue** for every LLM-backed step (main generation, summaries, SceneTracker, Pathfinder, Cohesion enforcement, dynamic characters, illustration prompts). A row is a unit of work, not a chat artifact: results are applied to chats/messages by the processors, then the row is thrown away. Pipeline overview: `../../../CohesiveRP.Core/LLMProviderProcessors/CLAUDE.md` and `docs/ADDING-A-PIPELINE-STEP.md`.

## Files
- `BackgroundQueryDbModel`: the row (tags, dependency tags, status, priority, `Content` capped at 16 KB, `ChatId`, `LinkedId`, `RetryCount`, focused-generation timestamps). `Tags` / `DependenciesTags` are JSON columns (`[JsonValueConverter]`).
- `BusinessObjects/BackgroundQuerySystemTags`: the step vocabulary. Stored as strings. Enum names are matched against `ChatCompletionPresetType` (lower-cased) and against `DependenciesTags`, so **renaming a value breaks persisted rows and scheduling**. Values are not contiguous (some are commented-out reservations, `sceneAnalyze` is legacy/unlinked): never renumber.
- `BusinessObjects/BackgroundQueryStatus`, `BackgroundQueryPriority` (Lowest 0 ... Highest 6).
- `BackgroundQueriesDal` (+ interface). Query model for creation lives in `../../QueryModels/BackgroundQuery/CreateBackgroundQueryQueryModel`.

## Status machine
```
Pending ──lock──▶ InProgress ──processor ok──▶ ProcessedWaitingForFinalInstruction? 
   ▲                  │                               │ lock
   │ re-queue         ▼                               ▼
   └──────────── (processor sets Pending)     ProcessingFinalInstruction ─▶ Completed
                      └──────────────────────────────────────────────────▶ Error
```
- **Pending**: waiting. **InProgress**: locked by the worker, LLM call running.
- **ProcessedWaitingForFinalInstruction / ProcessingFinalInstruction**: two-phase queries (the LLM output was generated and stored in `Content`, but applying it must wait, e.g. for `main` to finish or for the user's swipe/edit state). Only used by steps that opt in.
- **Completed / Error**: terminal. Processors set these themselves, the worker only persists. Terminal rows are removed on next startup and filtered out of `GetBackgroundQueriesByChatIdAsync`.
- Processors re-queue by setting `Pending` (typical when a dependency isn't ready or the provider failed transiently); `RetryCount` is the processors' retry budget, the DAL does not enforce it.

## Startup crash repair (`Cleanup`, runs in the constructor)
1. `EnsureCreated`, then delete Completed/Error rows (fire-and-forget).
2. `InProgress` → `Pending` and **`Content` cleared** (the LLM call died with the process; any partial text is untrustworthy).
3. `ProcessingFinalInstruction` → `ProcessedWaitingForFinalInstruction`, **`Content` kept** (the generation was complete, only the application step needs a redo).
So processors must be idempotent in their "apply result" phase.

## Scheduling semantics (implemented in `Core/BackgroundServices/BackgroundQueries/BackgroundQueriesWorker`, relies on this DAL's shape)
- The worker polls every 1 s (5 s after an unhandled error) via `GetPendingOrProcessingBackgroundQueryAsync` (Pending, InProgress, and both final-instruction states).
- **Dependencies**: a query is skipped while any *other* query **of the same chat** (any of the 4 active states, InProgress included) carries a tag listed in its `DependenciesTags`. Empty/null = runnable. So `DependenciesTags` express "must not start until these steps are gone from the queue", they do not carry data. Different chats never block each other.
- **Choosing**: highest `Priority`, then oldest `CreatedAtUtc`. If exactly one query is runnable, the idle-provider tag filter and priority comparison are skipped.
- One locked query at a time per loop iteration, but processing runs in a detached task (30 min cap), so queries from different tags/chats overlap. Concurrency per provider is *not* enforced yet (`GetTagsFromIdleProvidersAsync` is a debug stub returning every preset type).
- "Lock" is just a status update. SQLite offers no conditional update here, so correctness depends on there being a single worker instance.
- `DynamicCharacterCreator` sets `DependenciesTags` to *all* tags, i.e. it runs only when the chat's queue is otherwise empty. A new tag is automatically included.

## DAL behaviour and conventions
- Fail-soft like the other DALs: errors log a unique GUID and return null/false. Callers must check; a null from `GetPendingOrProcessingBackgroundQueryAsync` makes the worker idle silently.
- `Get*ByFuncAsync(Func<DbSet,...>)` executes caller-supplied LINQ synchronously on the shared context. Use it for ad-hoc queries, but keep predicates translatable and cheap.
- Uses a long-lived `dbContext` from the base class (the injected factory is unused). `Update` replaces the whole row, so concurrent writers (worker monitor loop + processor) can overwrite each other's `Status`/`Content`. This is why the worker only re-saves the same tracked instance.
- `DeleteBackgroundQueriesByChatIdAsync` is called when a chat is deleted; deleting a chat mid-generation leaves processors holding rows that no longer exist (updates then return false).
- `GetAllPendingQueriesAsync` is currently unused by the worker (commented out); keep it in sync if revived.

## Who creates rows
- Queuers in `Core/LLMProviderProcessors/Queue/{BeforeMainGeneration,DuringMainGeneration,AfterMainGeneration,AfterPostGeneration}`, `SummaryService`, and a few processors that chain follow-ups (SceneTracker post-process, Cohesion, dynamic character creation).
- Pattern: queuers choose `Priority` and `DependenciesTags` to encode ordering (e.g. everything after-main depends on `main`).

## Editing guide
- New tag: append to `BackgroundQuerySystemTags` with a new number, register in `LLMProviderQueryerFactory` and `PromptContextBuilderFactory`, add a queuer or caller, and pick dependencies deliberately (circular dependencies deadlock the chat's queue silently: neither runs).
- New status: update the worker's lock/monitor loop, `Cleanup`, `GetPendingOrProcessingBackgroundQueryAsync`, the chat-id filter, and the frontend's queue/polling display if it shows states.
- Raising `Content` size: it is a SQLite `MaxLength`, not enforced as truncation; the model is created with `EnsureCreated` and no migrations, so existing databases keep the old schema.
- Never keep results long-term in this table; persist them in their real home (messages, summaries, trackers).
