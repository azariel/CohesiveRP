# Recipe: adding a new LLM pipeline step

A "step" is one background LLM call that reads story state, produces something, stores it and (usually) influences a later prompt. Examples: scene tracker, narrative direction, prose guardian, character status update. A step crosses all layers; missing one of the items below yields a step that silently never runs or never reaches the prompt. Work through the list in order. Use an existing, similar step as a template (see "Templates").

## 0. Design decisions first
- **When does it run?** Before `main` (its result feeds the reply), during, after `main`, or after the post-generation steps. This decides the queuer file and the dependencies.
- **What does it depend on?** `DependenciesTags` = tags that must be finished (not merely started) first. Does `main` have to wait for it? Then `main`'s dependency list in `AddNewMessageWorkflow` must include your tag (and `SwipeMessageWorkflow` if a swipe must re-run it).
- **What does it produce and where is it stored?** Usually a "chat addition" table keyed by `ChatId` (one row per chat) with a `Content` and a cooldown/inject flag, or a field in an existing aggregate.
- **Does it need strict JSON?** Then define a DTO with `[JsonSchemaRequired]` fields and use `StrictJsonSchemaGenerator.Generate<T>()` in the preset.
- **Can it change the AI reply?** Then the UI must keep the reply provisional until the step is done (see 8).
- **Retry safety**: after a crash the BackgroundQueries DAL resets in-flight work, so the processor's final handler must be idempotent.

## 1. Storage (`CohesiveRP.Storage`)
1. `BackgroundQueries/BusinessObjects/BackgroundQuerySystemTags`: new tag **appended** (new number).
2. `QueryModels/Chat/ChatCompletionPresetType`: new preset type, appended.
3. `StorageConstants`: `DEFAULT_<STEP>_COMPLETION_PRESET` GUID.
4. `DataAccessLayer/ChatCompletionPresets/BusinessObjects/Format/PromptContextFormatTag`: tags for new prompt sections the step needs (instructions tag; a tag to inject its result into other prompts). Appended.
5. Injector class in `Injectors/` (or `Injectors/Cohesion/`): directive text, elements, `MaxTokensToGenerate`, optional JSON schema. Register it in `ChatCompletionPresetsDal.Cleanup`.
6. Result storage: DbModel (+ `DbSet` in `Common/StorageDbContext`), `IXxxDal`/`XxxDal` (copy `ChatAdditions/ProseGuardian`), `BusinessObjects`.
7. `Settings/GlobalSettingsDal` seed: add the preset type to the `ChatCompletionPresetsMap` (with `IsDefault`) and to the `Tags` of the provider(s) that should serve it. Without a provider serving the type the query never starts.
8. Existing databases: seeds only run on empty tables. Add an insert-if-missing step for the preset and the settings map entry, and make sure existing chats get a `SelectedChatCompletionPresets` entry for the new type (otherwise the prompt cannot be built for old chats).

## 2. Core (`CohesiveRP.Core`)
1. `Services/IStorageService` + `StorageService`: methods for the new DAL.
2. `PromptContext/Builders/...`: builders for the new tags (instructions builder, result-injection builder). Register them in `PromptContextElementBuilderFactory` (switch on `PromptContextFormatTag`). If processors need data from a builder after the call, expose it with a shareable link.
3. `PromptContext/PromptContextBuilderFactory` (maps tag -> preset type): register the new pair.
4. `LLMProviderProcessors/<Area>/<Step>LLMQueryProcessor`: derive from `LLMQueryProcessor`; override `ProcessCompletedQueryAsync` (parse with `LLMResponseParser`, validate, store, set `Completed`; on a recoverable problem reset to `Pending` and `RetryCount++`). Register the tag -> processor mapping in `LLMProviderQueryerFactory`.
5. `LLMProviderProcessors/Queue/<Stage>/LLMProviderProcessorQueuer<Stage>`: enqueue the step with tags, priority, dependencies. Honour the feature toggle if it is optional (`GlobalSettings.FeaturesSettings`).
6. If it is gated by volume (like summaries), put the decision in a service (`SummaryService` style), not in the queuer.
7. If the step's output is injected into `main`, update `MainLLMQueryProcessor.ProcessCompletedQueryAsync` bookkeeping (cooldowns, "injected once" flags) as done for narrative direction/architecture and rolls.

## 3. Core.WebApi
1. `AddNewMessageWorkflow` / `SwipeMessageWorkflow`: dependencies of `main`, and whether a swipe re-runs the step.
2. `DeleteSpecificMessageWorkflow`: reconcile derived state if your result is tied to a message.
3. `DeleteSpecificChatWorkflow`: delete the new per-chat rows.
4. If the user can see/edit the result: DTOs, workflow, controller route, registration in `CustomServices.cs` (workflows and DALs are singletons; also register the DAL there).

## 4. Frontend (`CohesiveRP.UI.WebFrontend`)
1. `BackgroundQueriesStatusComponent.getTagsLabel`: label for the tag (otherwise the status pill is unlabeled).
2. `UserInputComponent` `GENERATION_TAGS`: add the tag if the step can rewrite the AI reply.
3. Settings screen: preset-type lists / provider tag options; `ChatCompletionPresetsResponseDto` constants (`ALL_FORMAT_TAGS`, `FORMAT_TAG_LABELS`) for new prompt tags.
4. A view/editor for the result, if any (module doc: `src/main/components/modules/CLAUDE.md`).

## 5. Verify
- Delete the test DB or use a chat created after the change, send a message, watch the status pills.
- Open the prompt view (flask icon) for the step's tag: the sections appear in the expected order and placeholders are replaced.
- Read `logs/prompts` for the provider: the schema (if any) and the response.
- Kill the backend while the step runs, restart: the step is retried once and does not duplicate data.
- Swipe and delete the last message: derived state is reconciled.
- Update every CLAUDE.md you touched (pipeline, Storage, presets, frontend).

## Templates (read these before writing yours)
| Need | Copy from |
|---|---|
| Free-text guidance stored per chat and injected later | ProseGuardian / NarrativeDirection (`LLMProviderProcessors/ChatAdditions`, `Storage/.../ChatAdditions`) |
| Strict JSON result with validation and retries | SkillChecksInitiator, SceneTrackerValidator |
| Surgical edits on the reply | Cohesion: ProseValidator + ProseEditor |
| Step triggered by volume of messages | Summary (`SummaryService`) |
| Step that asks the user a question | Dynamic character creation + `InteractiveUserInput` |
