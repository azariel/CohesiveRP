# CohesiveRP.Core/Services

Three services that every other part of Core depends on: the **storage facade**, the **LLM HTTP gateway**, and the **summary scheduler**. All are singletons registered in `Core.WebApi/CustomServices.cs`.

## `IStorageService` / `StorageService` - the only door to persistence
Core code never injects a DAL (`CohesiveRP.Storage/DataAccessLayer/*`) directly. `StorageService` is a thin facade (~150 methods) over every DAL: chats, hot/cold messages, characters, character sheets (blueprints) and sheet *instances* (per chat), personas, lorebooks and lorebook instances, global settings, chat completion presets, background queries, LLM API queries, summaries, scene tracker/analyzer, interactive user inputs, illustration queries, rolls, and the chat-additions artifacts (narrative direction/architecture, prose guardian, reflection, cohesion tables).
- Injecting all DALs into the `StorageService` constructor is intentional: it forces their constructors to run at startup, which seeds default data (default presets, settings...). Adding a DAL means adding it to `CustomServices` **and** to this facade.
- Messages are split into *hot* (recent, editable, read by builders) and *cold* (archived). Builders only look at hot messages (`HotMessagesDbModel.NbColdMessages` tells how many exist).
- Business rules do not belong here; keep methods as mapping/delegation. Storage tech (SQLite, JSON columns, DbContextFactory) is described in `CohesiveRP.Storage/CLAUDE.md`.

## `HttpLLMApiProviderService` - the LLM gateway
`QueryApiAsync(tag, allProviders, providersForThisPreset, promptContext, backgroundQuery, token)` returns an `IHttpLLMApiQueryResponseDto` or `null`.

Provider selection (the user can configure many inference servers, each tagged with the preset types it may serve):
1. Candidates are the providers whose `Tags` contain the query's `ChatCompletionPresetType`, ordered by `Priority`.
2. A provider is usable when the number of **running** `LLMApiQuery` rows for it (stored in DB, so concurrency is visible to every worker/process) is below `ConcurrencyLimit` and its error state allows it.
3. Error state is in-memory per provider: `ErrorsBalance` goes up on failure/`null` response and down on success; when `ErrorsBehavior.NbErrorsBeforeTimeout` is reached the provider is put in timeout for `TimeoutInSeconds`. `FallbackStrategies` redirect to another provider once the primary reaches an error threshold (the fallback must itself be below its concurrency limit and error limits).
4. No usable provider => `null`. The caller (`LLMQueryProcessor.ProcessQueryAsync`) turns that into "back to Pending and retry later", so a down/busy server never loses a query.

Then: insert an `LLMApiQuery(Running)` row, build the payload with the provider type's `ILLMApiQueryPayloadBuilder`, POST, and always delete the row in `finally`.
- Streaming (`provider.Stream`): SSE `data:` frames are parsed (`delta.content`, falling back to `delta.reasoning_content`) and appended to `backgroundQuery.Content` **while generating**, persisting each chunk so the UI can show live text by polling the background-query endpoints. The final answer is wrapped in a `DirectMessagesResponseDto`.
- Non-streaming: the body goes through `LLMApiQueryResponseDtoConverter` (per `LLMProviderType`).
- Prompts and responses are logged to `logs\prompts\<providerName>\<queryTags>.log` (very useful when debugging prompt builders).
- "Connection actively refused" delays 30 s before returning `null` to avoid hammering a dead server.

### `Progress/` - progress of the running queries
`LLMQueryProgressTracker` (singleton) is informative only. The gateway reports start, streamed chunks and end. `GetBackgroundQueriesByChatIdWorkflow` returns the snapshot as `progress`.
- State and history stay in memory (deliberate exception to "no process-level caches"). A restart clears them.
- `prompt` phase: the inference server does not report prompt processing over its API. The percent is an estimate: elapsed time against earlier queries of the same provider and tags.
- `generation` phase: reply length so far (characters) against the median AI hot message (`main`) or earlier queries (other tags).
- `percent` stays within 1-99, or is null without history. A non-streaming provider reports `waiting`.
- Its methods never throw: a failure there must not affect a generation.

### `LLMApiProvider/` - payload and response adapters
- `ILLMApiQueryPayloadBuilder` (+ factory keyed by `LLMProviderType`): `OpenAILLMApiQueryPayloadBuilder` for `OpenAICustom` (any OpenAI-compatible server; the project targets local KoboldCPP and similar). `KoboldCppLLMApiQueryPayloadBuilder` extends it for `KoboldCpp` (see `LLMApiProvider/CLAUDE.md`). The OpenAI builder maps the prompt messages, `MaxTokensToGenerate` (default 2048), and the provider's `SamplingSettings` (temperature, min_p, top_p/top_k, DRY, XTC; penalties and stop sequences are currently commented out). When the preset carries a JSON schema it sends `response_format` with `strict: true` so structured outputs are enforced server-side. `TryGetPayloadAsSimpleString` renders a payload as readable text for prompt previews.
- `OpenAI/BusinessObjects/Request|Response`: the wire DTOs. Response implements `IHttpLLMApiQueryResponseDto` (`Messages`), see `../HttpLLMApiProvider/CLAUDE.md`.
- `LLMApiResponseMessage`: neutral message class used to deserialize `BackgroundQuery.Content` back into messages in every processor.
- To support a new provider type: add the value to `LLMProviderType` (Storage), implement builder + DTOs, extend `LLMApiQueryPayloadBuilderFactory` and `LLMApiQueryResponseDtoConverter`, expose it in the settings UI.

## `SummaryService` - the memory pyramid scheduler
(Processors that apply the results, relevant-summaries behaviour and known bugs: `../LLMProviderProcessors/Summary/CLAUDE.md`.)

Long roleplays outgrow the context window, so history is compressed in tiers. This service only **decides when** to queue a summary query; generating and storing is in `LLMProviderProcessors/Summary`.

| Tier | Trigger | Result |
|---|---|---|
| short | unsummarised hot messages >= `NbRawMessagesToKeepInContext + Short.NbMessageInChunk`; takes the oldest chunk beyond the reserved raw tail | one short-term entry, source messages flagged `Summarized` |
| medium | tokens of all short entries >= `Short.MaxShortTermSummaryTokens` | merged into one medium entry, shorts deleted |
| long | tokens of mediums >= `Medium.MaxTotalSummariesTokens` | merged long entry |
| extra | tokens of longs >= `Long.MaxTotalSummariesTokens` | merged extra entry |
| overflow | tokens of extras >= `Extra.MaxTotalSummariesTokens` | the single, always-rewritten "fading" overflow summary |

(Each tier's threshold is read from the *lower* tier's settings block, not its own.)
- `EvaluateSummaryAsync` skips a tier when a query of that tag is already pending/processing, and is called after each main generation and when a user message is added (fire-and-forget).
- Summary queries are Low / VeryLow priority and depend on `main`, `sceneTracker`, `skillChecksInitiator`, `reflection`... so they never delay the user's turn.
- `FlushComputedSummaryAsync` clears `RelevantSummaryInformationFromMostRecentStoryContext` (the LLM-selected relevant-summaries blob) after each main so a stale selection is never injected; builders then fall back to injecting all tiers. Note: it mutates the model but does not call `UpdateSummaryAsync` itself, verify persistence if you rely on it.
- Token counting uses `Common/Utils/TokensUtils`.

## Editing guide
- Changing summary thresholds: they are user settings (`GlobalSettings.Summary`), also edited in the UI Settings tab.
- Changing provider selection rules: keep the invariant "no provider => `null` => retry", and keep concurrency counted from DB rows, not memory.
- Please suggest updates to this file when scheduling rules or provider types change.
