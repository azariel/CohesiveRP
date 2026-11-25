# CohesiveRP.Core

The backend "brain" of CohesiveRP, a web application for roleplay between a user and LLMs, designed so the story stays **coherent over very long sessions** (hundreds of messages, many characters). It is a class library (.NET, `net10.0`, `Nullable` disabled) consumed by `CohesiveRP.Core.WebApi` (HTTP + hosting + DI + workflows). It references `CohesiveRP.Common` (shared utils, DTO base types, HTTP/WebSocket clients, logging) and `CohesiveRP.Storage` (SQLite persistence, DAL, DB models, presets/settings).

```
CohesiveRP.UI.WebFrontend (React/TS)  --HTTP-->  CohesiveRP.Core.WebApi (controllers, workflows, DI, hosted workers)
                                                        |
                                                  CohesiveRP.Core   <--- this folder
                                       /------------|------------\
                          CohesiveRP.Storage   LLM inference APIs   ComfyUI (images)
                       (via Services/StorageService)  (OpenAI-compatible)
```

## The idea: a user turn is a pipeline of small LLM calls
Instead of one giant prompt, each user message triggers several specialised calls, scheduled by dependencies and priorities:
1. Before the reply: scene tracker (who/where/when, outfits, expressions), skill-check initiator (backend rolls dice for character actions using Pathfinder-style sheets), narrative direction, relevant summaries.
2. The **main** reply, with a prompt assembled from a user-editable preset (characters, lorebooks, summaries, scene, rolls, direction, prose directives).
3. After the reply: prose validation (safe surgical edits), prose guardian (directives for the next reply), character status upkeep, summaries (short -> medium -> long -> extra -> overflow), narrative architecture, and optional creation of newly discovered characters with generated avatars.
Every step persists its result so later prompts can inject it. The UI never waits for these: it gets a query id and polls.

## Core vocabulary
- **BackgroundQuery**: the unit of work (tags, priority, `DependenciesTags`, status, content, `LinkedId`, `RetryCount`), stored in DB. **Tag** (`BackgroundQuerySystemTags`) selects the processor; **`ChatCompletionPresetType`** selects the prompt preset and LLM providers.
- **Processor** (`ILLMQueryProcessor`): builds a prompt, performs the call, interprets the result.
- **Prompt context**: preset-driven prompt composed by element builders.
- **Character / CharacterSheet (blueprint) / CharacterSheetInstance (living copy per chat)**, **Persona** (the user's character), **Hot/cold messages**, **SceneTracker**, **Summary tiers**, **Lorebook (+ instance state per chat)**, **Rolls**, **InteractiveUserInput** (backend asks the user a question).

## Folder map (each has its own CLAUDE.md with more detail)
| Folder | Responsibility |
|---|---|
| `LLMProviderProcessors/` | One processor per background-query tag; the pipeline queuers; the business rules applied to every LLM output. Start here to understand behaviour. |
| `PromptContext/` | Turns a preset + chat state into the prompt, builder by builder; shareable links back to processors. |
| `BackgroundServices/` | Hosted workers: the query scheduler and the ComfyUI avatar producer. |
| `Services/` | `StorageService` facade, `HttpLLMApiProviderService` (provider selection/HTTP/streaming), `SummaryService` (when to summarise). |
| `HttpLLMApiProvider/` | The provider-agnostic LLM response contract. |
| `ComfyUI/` | ComfyUI client and workflow injectors for avatar generation. |
| `CharacterCards/` | Read/write PNG character cards (CohesiveRPv1, CCv3, Chara). |
| `Lorebooks/` | Import of lorebooks (CCv3); runtime rules are summarised there. |
| `Utils/` | Character name helpers and the shared avatar folder layout. |
| `DtoConverters/` | External lorebook formats -> storage model. |
| `CoreConstants.cs`, `WebConstants.cs` | ComfyUI workflow paths; public asset folder names (served by the frontend). |

Related outside this project: `../CohesiveRP.Core.WebApi/Workflows` (use-cases that enqueue the queries above), `../CohesiveRP.Storage` (what is persisted and how), `../CohesiveRP.UI.WebFrontend` (consumer; has its own CLAUDE.md).

## Cross-cutting rules
- **Always go through `IStorageService`**; never inject DALs here. All state is per `ChatId`.
- **The database is the source of truth**, not memory: workers, processors and the UI observe the same `BackgroundQuery` rows, so anything must survive a restart and be safe to retry.
- **LLM output is untrusted**: parse with `LLMResponseParser.ParseOnlyJson`, validate, and on failure set the query back to `Pending` (retry) rather than corrupting state. Edits to user-visible prose have hard guard rails (see `LLMProviderProcessors`).
- **Dependencies are the scheduler**: ordering between steps is expressed only through `DependenciesTags` + priority. A wrongly broad dependency starves a step; a missing one lets it race the main generation.
- **A change in one place usually needs 3-4 others**: tag, preset type, prompt builder, processor, queuer, default preset in Storage, UI. See the checklists in the sub-folder docs.
- Features and thresholds are user settings (`GlobalSettings.FeaturesSettings`, `Summary`, provider configs); do not hard-code new tunables without a TODO to expose them.
- Logging: `LoggingManager.LogToFile(<fixed GUID>, message, exception)`; each call site uses its own unique GUID (generate a new one for new log lines). LLM prompts/responses are logged per provider under `logs/prompts`.
- Windows-first paths (backslashes, `WebConstants`), because the project runs on Windows 11.
- Namespaces do not always match folders (`LLMProviderManager`, `Workflows.Chat`, worker namespaces). Do not rename without checking `CustomServices.cs`.

## Known rough edges (verify before building on them)
- Retry of a failing query has no cap and no backoff beyond small delays.
- Scheduler "locking" is not atomic and `GetTagsFromIdleProvidersAsync` is a stub.
- Several pipeline steps exist but are intentionally disabled (reflection, skill-check descriptor, characters adherence, prose edition/style chain, legacy scene analyzer).
- Some large processors (`MainLLMQueryProcessor`, `SkillChecksInitiator...`) mix orchestration and bookkeeping; prefer extracting helpers instead of growing them.

Please suggest modifications to this file (and the sub-folder ones) whenever a change invalidates them.
