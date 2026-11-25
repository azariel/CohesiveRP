# CohesiveRP.Core/BackgroundServices

Long-running `BackgroundService`s (hosted services) that make the application asynchronous: the user posts a message and gets an immediate response with a `MainQueryId`, while workers do the slow LLM and image work and the UI polls. Registered in `Core.WebApi/CustomServices.cs` via `AddHostedService`.

There are three workers in the solution; two live here, one in `CohesiveRP.Core.WebApi/BackgroundServices` (it needs a WebApi workflow):

| Worker | Owns | Cadence |
|---|---|---|
| `BackgroundQueries/BackgroundQueriesWorker` | all LLM `BackgroundQuery` rows | polls every 1 s (5 s after an error) |
| `Characters/IllustratorMainAvatarsQueriesWorker` | `IllustrationQuery` rows -> ComfyUI images | polls every 10 s (30 s after an error) |
| `Core.WebApi/.../DynamicCharactersCreatorWorker` | `InteractiveUserInput` rows answered "yes, create this character" | polls every 30 s (60 s after an error) |

Namespace trap: `IllustratorMainAvatarsQueriesWorker` is declared in `CohesiveRP.Core.WebApi.BackgroundServices.Characters.DynamicCharactersCreator` although it sits in Core.

## `BackgroundQueriesWorker` - the scheduler of the whole LLM pipeline

The state lives in the database (`BackgroundQueryDbModel`), not in memory, so queries survive restarts and the UI can observe them.

Status machine (`BackgroundQueryStatus`):
```
Pending -> InProgress -> ProcessingFinalInstruction -> Completed
   ^           |                    |                     (or Error)
   +-----------+--------------------+   (retry: processor resets to Pending, RetryCount++)
ProcessedWaitingForFinalInstruction -> ProcessingFinalInstruction   (two-phase queries, picked up again later)
```
Per loop iteration:
1. Load every pending/processing query (`GetPendingOrProcessingBackgroundQueryAsync`).
2. **Dependency filter**: a query is skipped while another query *of the same chat* carries any of its `DependenciesTags` (pending or running). This is the mechanism that orders the whole pipeline (scene tracker before main, main before prose validator, ...). It also means an unfinished/failing dependency blocks everything behind it, so a query stuck in `Error`-less limbo is the first thing to check when "nothing happens".
3. Among runnable `Pending`/`ProcessedWaitingForFinalInstruction` queries pick the highest `Priority` (`Lowest`..`Highest`), oldest `CreatedAtUtc` first, flip it to `InProgress`/`ProcessingFinalInstruction`, and persist.
4. `LLMProviderQueryerFactory.GenerateAsync` builds the processor and prompt; `QueueProcessAsync` starts the LLM call on the thread pool (so several queries can run concurrently as long as dependencies allow and providers have concurrency slots).
5. A monitor task (30 min max) watches the in-memory model and keeps saving it (streamed content is written to the DB through the provider service). When the status becomes `ProcessingFinalInstruction` it calls `processor.ProcessCompletedQueryAsync()` once, then saves the final state. `Error` just saves and drops. `Pending` (retry) is re-picked by the main loop after a short delay.

Known limitations to keep in mind (all noted as TODOs in the code):
- "Locking" is logical, not an atomic DB compare-and-set; it relies on this being the only consumer in a single process.
- `GetTagsFromIdleProvidersAsync` is a debug stub that allows every preset type; the intended behaviour is to only start queries whose providers have free concurrency (today the concurrency check happens later, inside `HttpLLMApiProviderService`, which returns `null` and sends the query back to `Pending`).
- The tag/priority filter only runs when more than one query is runnable; with exactly one runnable query it is taken as is.
- Completed queries are never garbage-collected yet (TTL TODO); `DeleteBackgroundQueriesByChatIdAsync` clears them when a chat is deleted.

Do not put business logic in the worker. Logic belongs in the processors (`../LLMProviderProcessors/CLAUDE.md`); the worker only schedules.

## `IllustratorMainAvatarsQueriesWorker` - ComfyUI image production

Turns `IllustrationQuery` rows (created by `IllustrationPromptInjectionForCharacterAvatar` processor, `AddIllustrationQueryWorkflow`, or the UI) into avatar images on disk, using `../ComfyUI` (client + workflow injectors).
- Only started if `GlobalSettings.FeaturesSettings.EnableComfyUI` was true **at startup** (checked once; changing it needs a restart). It also checks `IComfyUiClient.IsAvailableAsync` for each query and, when ComfyUI is down, restores the query status and sleeps 10 minutes.
- Two kinds of work, selected by `query.Expressions`:
  - *Source avatars* (no expressions): up to 5 images per outfit into `characters/<name>/raws/<outfit>/c_s_<seed>.png` with the `MainAvatarGenerator` workflow and a random seed. The cap exists on purpose to avoid filling the disk (TODO configurable).
  - *Expression avatars*: for each source avatar of the outfit, run the `AvatarVariantsGenerator` workflow (IPAdapter locks identity on the uploaded source image) for each requested expression, with the **same seed parsed from the source filename** (`s_<seed>`), into `characters/<name>/expressions/<outfit>/<expression>/c_s_<seed>_e_<expression>.png`. A seed already present in the target folder is skipped (idempotent re-runs).
- Two-pass completion: status goes `Pending -> PartialCompletion -> Completed`. The first pass generates one image per expression (`limit = 1`) so the UI gets a usable set fast; the second pass fills in the rest. Afterwards `CharacterAvatarsUtils.RefreshDefaultAvatars` (re-)selects `avatar.png` files.
- Prompt composition is code, not preset: positive prompt = quality tags + gendered/age tags derived from `CharacterSheet.Gender` and `AgeGroupAppearance` + the outfit's `IllustratorPromptInjection` + a per-expression tag dictionary (and negative tags for expressions that must not smile). Resolution is fixed 832x1216. When changing prompts, keep the age-group tag logic untouched/strict: it is a content-safety guard for how a character's apparent age is depicted.
- Files are written under the web frontend `public/` folder (`WebConstants`), so the UI serves them statically; folder conventions are in `../Utils/CLAUDE.md`.
- Output files are named by seed, not by `AvatarGenerationRequest.CharacterId` prefix (the prefix only affects ComfyUI's own save name).

## `DynamicCharactersCreatorWorker` (in Core.WebApi, described here for context)
Polls `InteractiveUserInput` rows in `Pending`/`Error`. It only proceeds when no non-summary LLM call is running, a provider tagged `DynamicCharacterCreation` has a free slot, and the chat has **no** pending background query (character creation must never slow down chatting). `UserChoice == false` completes the input immediately; otherwise it queues the `dynamicCharacterCreation` background query (Lowest priority, blocked by nearly all tags) and moves the input to `WaitingOnBackgroundTask`. The remaining chain is described in `../LLMProviderProcessors/CLAUDE.md`.

## Editing guide
- A new worker needs: class here (or Core.WebApi if it needs workflows), `AddHostedService` in `CustomServices.cs`, catch-all try/catch with a delay (an unhandled exception would kill the host loop), and a polling delay that does not hammer SQLite.
- Never `Task.Delay` the main loop for long (it stalls all queries); the Illustrator worker can because it is its own loop.
- Please suggest updates to this file when statuses, cadence or the scheduling rules change.
