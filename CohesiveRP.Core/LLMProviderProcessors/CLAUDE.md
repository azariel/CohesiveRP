# CohesiveRP.Core/LLMProviderProcessors

This is the heart of CohesiveRP's "cohesion" promise. Every LLM call the backend makes is a **background query** with a tag (`BackgroundQuerySystemTags`), and every tag is handled by exactly one **query processor** in this folder. A single user turn fans out into a dependency-ordered pipeline of small, specialised LLM calls (scene tracking, skill checks, narrative direction, the main reply, prose validation, summaries, character upkeep...) so that the story, the characters and the prose stay coherent over hundreds of messages.

Read `../CLAUDE.md` first for the overall picture; `../BackgroundServices/CLAUDE.md` for how queries are scheduled; `../PromptContext/CLAUDE.md` for how each prompt is built; `../Services/CLAUDE.md` for how the HTTP call is made.

> Namespace trap: this folder's namespace is `CohesiveRP.Core.LLMProviderManager` (base class, factory, `Main`) and `CohesiveRP.Core.LLMProviderProcessors.*` (everything else). Do not "fix" it blindly, `CustomServices.cs` and several files import both.

## The 4-way mapping (keep these in sync!)

Adding or renaming a query type touches all of these. If one is missing the query silently never runs (factory returns `null`) or fails at `InitializeAsync`.

| Piece | Where |
|---|---|
| `BackgroundQuerySystemTags` value | `CohesiveRP.Storage/.../BackgroundQueries/BusinessObjects` |
| `ChatCompletionPresetType` value (the user-editable prompt preset + which LLM providers can serve it) | `CohesiveRP.Storage/QueryModels/Chat` |
| Prompt builder switch case | `../PromptContext/PromptContextBuilderFactory.cs` |
| Processor switch case | `LLMProviderQueryerFactory.cs` (here) |

Several tags share a preset type (`shortSummary` -> `Summarize`; `medium/long/extra/overflowSummary` -> `SummariesMerge`). `SPECIAL_CharacterSheetGeneration` is not a background query at all, it is called synchronously by `Core.WebApi/Workflows/Characters/CharacterSheets/RegenerateCharacterSheetWorkflow`. `sceneAnalyze` / `SceneAnalyzer/` is legacy: the processor is commented out of the factory, kept only because its storage/builders still exist.

## Processor lifecycle (base class `LLMQueryProcessor`)

1. `LLMProviderQueryerFactory.GenerateAsync(query)` picks the processor from the query's tags (first match in enum order, ignoring `custom`) and calls `InitializeAsync()`, which builds the `IPromptContext`. No preset configured for the chat => build returns `null` => query goes to `Error`.
2. `QueueProcessAsync()` fires `ProcessQueryAsync()` on the thread pool: finds providers whose `Tags` contain the preset type, calls `IHttpLLMApiProviderService.QueryApiAsync`, stores the raw message array JSON in `query.Content` and sets status `ProcessingFinalInstruction`. A `null` response means "no provider free / API down": content cleared, status back to `Pending`, `RetryCount++` (there is no retry cap).
3. `BackgroundQueriesWorker` sees the status flip and calls `ProcessCompletedQueryAsync()`. **This is where each processor's business logic lives**: parse the LLM output, validate it, persist the domain object, queue follow-up queries, set the final status.
4. Convention for every override: call `base.ProcessCompletedQueryAsync()` first; on malformed JSON / empty output set `Pending` + `RetryCount++` (regenerate); on unrecoverable problems (missing chat, missing storage row) set `Error`; on success set `Completed` and `EndFocusedGenerationDateTimeUtc`.
5. LLM output is untrusted: always go through `LLMResponseParser.ParseOnlyJson` (strips thinking/markdown fences) then `JsonCommonSerializer`. Structured outputs are additionally enforced by the preset's JSON schema (`JsonSchemaDocument`) when the provider supports it.
6. Processors communicate with their prompt builder through `promptContext.ShareableContextLinks.FirstOrDefault(f => f.LinkedBuilder is XBuilder)`. That is how a processor learns *which* messages/summaries/characters were actually put in the prompt (e.g. summaries mark exactly those messages `Summarized`; the scene tracker learns the last message it covered).

## One user turn, end to end

Queuers (`Queue/`) create the `BackgroundQuery` rows. `DependenciesTags` means "do not start while a query with any of these tags is pending/in-progress **for the same chat**"; priority decides the order among runnable queries.

```
User message arrives (AddNewMessageWorkflow)
 |- QueueProcessorsOnBeforeMainGeneration   (Highest priority, user is waiting)
 |    relevantSummaries (if feature enabled)
 |    sceneTracker            (only once > 4 hot messages)
 |    skillChecksInitiator
 |    narrativeDirection      (first at > 5 messages, then when RefreshCooldown <= 0)
 |- QueueProcessorsOnDuringMainGeneration   (currently queues nothing; skillChecksDescriptor is disabled)
 |- main                      (depends on ALL of the above + prior proseGuardian)
 v
main completes (MainLLMQueryProcessor.ProcessCompletedQueryAsync)
 |- QueueProcessorsOnAfterMainGeneration
 |    proseValidator (depends on main)      -> applies sentence-level fixes to the AI reply
 |    proseGuardian  (High; depends on main + validators/editors) -> directives for the NEXT reply
 |- avatars for the new message + persona message, summaries (FlushComputed + Evaluate), cooldown/roll bookkeeping
 v
proseGuardian completes -> QueueProcessorsOnAfterPostGeneration
      narrativeArchitecture (VeryLow; first at > 50 messages, then when RefreshCooldown <= 0)
```

Side chains triggered by results:
- `sceneTracker` -> `sceneTrackerValidator` -> (`sceneTrackerRefiner`) -> `SceneTrackerPostProcess` -> `charactersCohesionEnforcement`, `characterStatusUpdate`, `characterRelationshipUpdate`, new-character detection (see below).
- Summaries are not queued by the queuers but by `Services/Summary/SummaryService.EvaluateSummaryAsync` (called after main and when a message is added).

Gotcha for queuer files: class and file names are not consistent (the `DuringMainGeneration` file declares `...QueuerDuringMainGeneration`/`BeforeMainGeneration` names inside `...AfterPostGeneration` namespaces). Match by the interface methods in `ILLMProviderProcessorQueuer`, not by file name.

## Folders

### `Main/` - the user-facing reply
`MainLLMQueryProcessor` turns the LLM answer into a persisted AI `Message` (macros `{{user}}`/`{{char}}` injected, thinking split from content via `ChatMessageParserUtils`), then does a large amount of post-turn bookkeeping:
- links the query to the new message (`LinkedId`), triggers `QueueProcessorsOnAfterMainGeneration`;
- lorebook sticky/cooldown upkeep (consumes the `TrackedLoreEntitesShareableContext` from `PromptContextLoreByKeywordsBuilder`, see `../Lorebooks/CLAUDE.md`);
- picks the avatar images shown in the UI for the AI message and for the last player message from the scene tracker's per-character `facialExpression` + `clothingStateOfDress` (fallback chain documented in `../Utils/CLAUDE.md`);
- summary flush/evaluate; decrements `NarrativeDirection.RefreshCooldown`, `NarrativeArchitecture.RefreshCooldown`, sets `NarrativeDirection.InjectInMainPrompt = false` (a direction is injected for exactly one reply); decrements `NbRemainingRollFreeze` / `NbRemainingInjectionTurns` on every skill-check roll.
Anything that must happen "once per AI reply" belongs here.

### `SceneTracker/`
(Detailed contract, storage semantics, presence rules and known bugs: `SceneTracker/CLAUDE.md`.)
The scene tracker is a JSON snapshot of the scene (date/time in the roleplay, location, themes, per-character mood/expression/outfit/state of dress/posture...). It drives avatars, in-story timestamps, and which characters are "in scene".
- `SceneTrackerLLMQueryProcessor`: stores the draft (`CreateOrUpdateSceneTrackerAsync`, which keeps `PreviousContent` so deleting a message can roll back one step) and queues the validator.
- `SceneTrackerValidatorLLMQueryProcessor`: an LLM critique. No recommendations => run post-process. Otherwise store them as `Suggestions` and queue the refiner.
- `SceneTrackerRefinerLLMQueryProcessor`: regenerates the tracker using the suggestions (the instruction builder injects `{{suggestions}}`), clears them, runs post-process.
- `SceneTrackerPostProcess` (shared service, registered in DI): the single place where a *validated* tracker has side effects:
  1. queue `charactersCohesionEnforcement`;
  2. stamp `InRoleplayDateTime` on the messages of the current turn;
  3. detect names without a `CharacterSheetInstance` and create `InteractiveUserInput` rows of type `NewCharacterDetected` (the user decides whether a "the guard" is a real character worth a sheet);
  4. presence tracking per `CharacterSheetInstance` (`ConsecutiveMessagesInScene`, `ConsecutiveMessagesAbsentFromScene`, `LastStatusCheckMessageId`, `LastConfirmedAbsentMessageId`) and queueing `characterStatusUpdate` when a character has accumulated enough *stable* messages.
  Presence is deliberately debounced: the tracker only lists the most important characters, so absence must persist for `RECENT_ACTIVITY_STABILITY_WINDOW` cycles before it counts as a real exit.
- `BusinessObjects` is excluded from compilation in the csproj (`Compile Remove`); the tracker DTOs (`VisualSceneTracker`, `BasicInformationSceneTracker`) live in Storage/Common.

### `Pathfinder/` - the pseudo-DnD layer
(Detail: `Pathfinder/SkillChecksInitiator/CLAUDE.md`, `Pathfinder/CharactersMutations/CLAUDE.md` for living character state, `Pathfinder/SkillChecksDescriptor/CLAUDE.md` for the roll description shown in the UI.)
Characters have Pathfinder-like attributes and skills. The LLM never decides success: the backend rolls.
- `SkillChecksInitiator/` (largest file in the project): the LLM lists which characters attempt which skill category (`PathfinderSkills`), with bonus, reasoning, who can resist and the in-story reactions to success/failure. The processor then (a) syncs the characters present in the scene, (b) guarantees a `CharacterSheetInstance` exists for every chat character and the persona (spawning one from the blueprint `CharacterSheet`, or a bare average sheet), (c) rolls dice per character/skill using the sheet, (d) rolls **counter-rolls** for each resisting character, (e) keeps a roll "frozen" for 1-3 turns (momentum, so the same skill doesn't re-roll every message) and injected for `NbRemainingInjectionTurns`, (f) drops rolls of characters who left the scene and exhausted rolls. Results are injected into the main prompt by `PromptContext/Builders/Pathfinder/SkillChecksResultsBuilder` (below 10 = sloppy; with counter-rolls the comparison decides; the LLM is told never to narrate the player's reaction).
- Swipe/delete must keep rolls coherent: `SwipeMessageWorkflow` re-increments the freeze/injection counters, `DeleteSpecificMessageByIdWorkflow` clears all rolls. Keep this symmetry if you change roll lifetimes.
- `SkillChecksDescriptor/`: writes a "what the player perceives" description into `ChatCharactersRolls.PlayerDescription`. Its queuing is currently commented out in `QueueProcessorsOnDuringMainGeneration`.
- `CharactersMutations/` (`characterStatusUpdate`): applies **diffs** (add/remove lists) to a character's live status in the chat's `CharacterSheetInstance` (magical effects, body status, wounds, goals, relationships, profession, arousal 0-100, recent events). Only characters listed in the shareable link are touched (the prompt contains a `<characters_to_check>` scope list; out-of-scope updates are discarded). Each checked instance gets `IsDirty = true` (protects it from being overwritten when the blueprint sheet is edited) and its checkpoint advanced. `CharacterStatusUpdateConstants` holds the tuning constants (window 5 messages, threshold 5 messages; both marked TODO configurable). The last `RECENT_ACTIVITY_STABILITY_WINDOW` messages are never analysed because the user can still edit/delete them. `characterRelationshipUpdate` (same folder) keeps each character's memory of the others and of the player; see `CharactersMutations/CLAUDE.md`.

### `Cohesion/` - fixing the reply after it is written
(Detailed rules, the dormant chain and known bugs: `Cohesion/CLAUDE.md`.)
Pipeline intent: validate the last AI message and apply only *safe*, surgical edits, never rewrite prose freely.
- Messages are split into stable sentence IDs (`S1`, `S2`...) by `Common/Utils/SentenceSplitter`. Dialogue sentences are `IsLocked` and can never be edited.
- `ProseValidatorLLMQueryProcessor` stores the recommendations (`ProseCohesion`) and **applies them directly** through `BusinessObjects/ProseMutationApplier`. Strict guard rails: only `DELETE` / `TRIM` / `REPLACE`, never the last sentence, never locked ones, each sentence edited once, at most 8 non-"planning-leak" edits, replacements cannot add words, contain quotes/line breaks or grow, a delete cannot orphan a paragraph-initial pronoun sentence or claim a repeat that does not overlap, and the result must keep >= 50% of the original length (otherwise the whole edit is dropped). "Planning" sentences (model thinking leaking into the prose, e.g. "I need to...") get looser rules.
- `ProseEdition` / `StyleEdition` apply a `FindReplaceResultDto` with the same kind of guards (duplicated logic; if you change one, change the others and `ProseMutationApplier`).
- `StyleValidator` stores style recommendations and queues `StyleEdition`.
- Current wiring: `QueueProcessorsOnAfterMainGeneration` only queues `proseValidator` and `proseGuardian`. The editor/style-validator/style-editor/adherence queue methods exist but are unused, and `proseValidator` does not chain to them. The dependency lists are already prepared for re-enabling them.
- `CharactersCohesionEnforcement stores a JSON report (`CharactersCohesionEnforcement` row per chat) that `PromptContext/.../CharactersCohesionEnforcerBuilder` injects into the next main prompt so characters keep acting in character.

### `ChatAdditions/` - steering the *next* reply
(Detailed rules: `ChatAdditions/CLAUDE.md`.)
These produce one stored artifact per chat that is injected into later main prompts.
- `ProseGuardian`: concrete writing directives derived from the last replies. High priority but *after* main, so it blocks the next main, not the current one. When it starts, it stamps `EndPostGenerationDateTimeUtc` on the reply (end of the turn, used by the UI reply estimate). On completion it triggers `QueueProcessorsOnAfterPostGeneration`.
- `NarrativeDirection`: what should happen next. Injected once (`InjectInMainPrompt`), then `RefreshCooldown` (random 3-15 turns) counts down before a new one is requested.
- `NarrativeArchitecture`: slow, background, VeryLow priority; the hidden overarching arc, scene directions, pacing and `staleDetected` (JSON, `BusinessObjects/NarrativeArchitecture`). Cooldown 10 turns. Only starts after ~50 hot messages.
- `Reflection/` (tag `reflection`, "thinking"): stores free-text reflection; its queue method is commented out in the before-main queuer, but main still lists it as an optional dependency.

### `Summary/`
- `ShortSummary`: summarises the messages the builder chose (`LastXMessagesToSummarize`), stores a short-term entry, then marks exactly those messages `Summarized`.
- `SummaryMerger` (medium/long/extra/overflow): merges N entries of the lower tier into one entry of the next tier and **deletes the merged lower-tier entries**. `overflow` is a single always-rewritten "fading" summary built from extra-tier entries.
- `RelevantSummaries`: asks the LLM which parts of all summaries matter for the latest user message and stores the result in `Summary.RelevantSummaryInformationFromMostRecentStoryContext`; when present the per-tier summary builders emit nothing and `RelevantComputedSummariesOnlyBuilder` is used instead. `SummaryService.FlushComputedSummaryAsync` invalidates it after each main.
Scheduling thresholds live in `../Services/CLAUDE.md`.

### `DynamicCharacterCreator/`, `DynamicCharacterSheetCreator/`, `Illustrator/` - auto-creating a character
(Detail: `DynamicCharacterCreator/CLAUDE.md` for the whole saga, `Illustrator/CLAUDE.md` for the avatar prompt step. `Reflection/CLAUDE.md`: dormant optional step.)
Chain, each step queued by the previous one (always Lowest priority, blocked by nearly everything so chatting is never delayed):
1. `SceneTrackerPostProcess` -> `InteractiveUserInput(NewCharacterDetected, WaitingUserInput)`; the UI asks the user.
2. User answers (`PutInteractiveUserInputQueryWorkflow`). `Core.WebApi` `DynamicCharactersCreatorWorker` picks it up when the chat is idle: declined -> `Completed`; accepted -> queue `dynamicCharacterCreation`, status `WaitingOnBackgroundTask`.
3. `DynamicCharacterCreatorLLMQueryProcessor`: creates the `Character` (creator "CoherentRp", tag `AUTO-GENERATED`), creates its public asset folders (`CharacterUtils.CreateCharacterAssets`), adds it to the chat, queues `dynamicCharacterSheetCreation`.
4. `DynamicCharacterSheetCreatorLLMQueryProcessor`: stores the blueprint `CharacterSheet`, creates/repairs the chat's `CharacterSheetInstance`, queues `illustrationPromptInjectionForCharacterAvatar`.
5. `IllustrationPromptInjectionForCharacterAvatarLLMQueryProcessor`: saves per-outfit `IllustratorPromptInjection` on the character (`IllustrationMapOutfits`), adds an `IllustrationQuery(CharacterMainAvatarGeneration)` and marks the original interactive input `Completed`. From there `IllustratorMainAvatarsQueriesWorker` (see `../BackgroundServices/CLAUDE.md`) renders images through ComfyUI.
The `LinkedId` of these queries carries JSON (`ShareableNewCharacterLinks`) to keep the chain tied to the original interactive input.

### `CharacterRefinement/` - refining an imported character card
Outside the BackgroundQueries pipeline: `CharacterCardsQueriesWorker` runs one `CharacterCardRefinementDbModel` at a time (tags, `DependenciesTags` per character, `Metadata` = alternate greeting index). `CharacterCardRefinementLLMQueryProcessor` serves every `CharacterCardRefinementTaskTag`: `CharacterCardRefinementFields` maps the tag to the character field and to its `ChatCompletionPresetType`, the generic `PromptContextBuilder` builds the prompt from the default preset of that type (`isChatless`: no chat, no persona, no characters), and the result is validated before it replaces the field. Greetings may only change their markup; the personality and concise description have length caps. A blank scenario or personality is written from the description (`{{description}}` / `{{scenario}}` placeholders of the input element), the concise description is stored without the character name (the LLM is told to skip it; `PromptContextRelevantCharactersBuilder` prefixes it with `{Name}: ` when injecting it), a Personality task queued for a card without scenario carries `Metadata` = `SCENARIO_INFERRED_METADATA` so the inferred scenario is not fed back into the personality, and wrapper tags echoed by the model are stripped before validation. Provider unavailable = `Retry` (task goes back to Pending); three rejected outputs or a missing preset/provider = `Failed` (task goes to Error, original text kept). A result is dropped if the user edited the field meanwhile. Input sections left empty are removed from the prompt (a model asks for the missing text otherwise). A concise description is cut to its first sentence and its leading name is removed before validation; a personality must be a comma-separated list.

## Editing guide
- New processor: add tag + preset type, builder case, factory case, processor class deriving `LLMQueryProcessor`, queue it from a queuer or from another processor, decide its `DependenciesTags` carefully (an over-broad dependency list starves the query; an empty one lets it run concurrently with a main generation), and add a default preset in Storage (`StorageConstants.DEFAULT_*`) plus the UI preset editor entry.
- Never block inside `ProcessCompletedQueryAsync` waiting for other queries; queue a new query instead.
- Everything is per chat (`ChatId`); a processor must not touch other chats' rows.
- When changing what a processor persists, check the matching prompt builder that reads it back, and the frontend component that displays it.
- Keep user-text safety rules (locked dialogue, no new words, length floor) intact when touching any `*Edition` / `ProseMutationApplier` code.
- Please suggest updates to this file whenever the pipeline wiring (queuers, dependency tags, enabled steps) changes.
