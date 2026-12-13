# DataAccessLayer/ChatCompletionPresets

**Chat completion presets are the prompt templates of CohesiveRP.** A preset describes, for one kind of LLM step, *which pieces of story state go into the prompt, in which order, with which wording*, plus generation limits and an optional JSON schema for the answer. Every LLM call in the system (the roleplay reply, the scene tracker, summaries, skill checks, validators...) is produced from a preset. Users edit them in the frontend (`modules/chatCompletionPresets`), and the whole prompt-engineering of the product lives here as data, not code.

This folder holds: the table (`ChatCompletionPresetsDbModel` + `ChatCompletionPresetsDal`), the template model (`BusinessObjects/Format`) and the **default preset injectors** (`Injectors/`, `Injectors/Cohesion/`) that seed a fresh database.

## The model
```
ChatCompletionPresetsDbModel { ChatCompletionPresetId, Name, Format }
Format = GlobalPromptContextFormat (stored as one JSON column)
   OrderedElementsWithinTheGlobalPromptContext : [PromptContextFormatElement]   <- the prompt, in order
   MaxTokensToGenerate    (default 2048)
   JsonSchemaName / JsonSchemaDocument   <- when set, the provider is asked for a strict structured answer
PromptContextFormatElement { Tag, Name, Enabled, Options { Format } }
```
- **`Tag` (`PromptContextFormatTag`)** selects the *builder* in `CohesiveRP.Core/PromptContext` that produces that section from the live chat state (e.g. `SceneTracker`, `LoreByKeywords`, `SummaryShortTerm`, `RelevantCharacters`, `LastUnsummarizedMessages`, `PathfinderSkillChecksResults`, `NarrativeDirection`, `LastAIMessageSentences`). `Directive` is the only "static text" tag: its `Format` *is* the content (several directives can be chained; they carry the authored instructions of each step).
- **`Options.Format`** is a template for how one item of that section is rendered, using placeholders such as `{{item_header}}`, `{{item_description}}`, `{{description}}` filled by the builder. `RelevantCharacters` has extended options (`PromptContextFormatElementRelevantCharactersOptions`: include known characters, include concise descriptions).
- **`CharacterRelationships`** is added at startup (insert-if-missing, right after `RelevantCharacters`) to every preset holding both a `CharactersCohesionEnforcer` and a `RelevantCharacters` element, i.e. the main reply preset. It runs at every startup, so disable the element instead of deleting it, otherwise it comes back. Its default element lives in `Injectors/CharacterRelationshipsElementDefaults`.
- **`Enabled`** switches a section off without deleting it (e.g. `Reflections` is disabled by default). Disabled or unknown-builder elements are skipped.
- Order matters: the builder concatenates the sections in list order into a single system message. The UI reorders with arrows.
- **Structured outputs**: presets whose answer is parsed by code carry `JsonSchemaDocument = StrictJsonSchemaGenerator.Generate<T>()` (Common). The DTO `T` decides the schema (`[JsonSchemaRequired]` marks required fields; `additionalProperties:false`). Changing `T` changes the schema of **newly seeded** presets only, so existing databases keep the old schema: keep DTOs backward compatible or migrate the stored preset.

## How a preset is chosen at runtime
```
GlobalSettings.ChatCompletionPresetsMap  (type -> preset, IsDefault)      <- edited in Settings UI
        | copied once, when a chat is created (Core StorageService.AddChatAsync)
        v
Chat.SelectedChatCompletionPresets  [ { Type: ChatCompletionPresetType, ChatCompletionPresetId } ]
        | PromptContextBuilder(chatId, presetType)
        v
ChatCompletionPresets row -> enabled elements -> element builders -> PromptContext (prompt + MaxTokens + JsonSchema)
```
- `ChatCompletionPresetType` (in `Storage/QueryModels/Chat`) = **kind of LLM step**; it also routes to LLM providers (`LLMProviderConfig.Tags` lists the types a provider serves). `BackgroundQuerySystemTags` = **which processor runs**. They are different enums that must be kept in step for each pipeline step (the mapping is in `Core/LLMProviderProcessors/CLAUDE.md`).
- A chat with no selection for a type cannot build that prompt: the builder logs and returns `null`, so the step silently does not run. Therefore **adding a new preset type does not reach existing chats** until their `SelectedChatCompletionPresets` get the new entry (and the global map needs an `IsDefault` entry for new chats).
- Editing a preset in the UI changes it for every chat that references it (presets are shared, not copied per chat).

## Seeding (`ChatCompletionPresetsDal.Cleanup`)
Runs in the constructor: **only when the table is completely empty** it inserts all defaults from the injectors (a single `SaveChanges`). Fixed GUIDs come from `StorageConstants.DEFAULT_*`. Consequences:
- Updating an injector's text/schema does not update existing databases.
- Adding a new injector does not add it to existing databases (it needs an explicit "insert if missing by id" step, which does not exist yet; consider adding one when introducing new default presets).
- Users may delete default presets; settings/chats can then reference missing ids (the builder returns null).
`UpdateChatCompletionPresetAsync` only overwrites `Name` and `Format`; `AddChatCompletionPresetAsync` forces a new GUID and `CreatedAtUtc` (callers cannot choose ids); delete is a plain delete with **no reference check** against chats/settings.

## Default presets (Injectors)
Each injector is an `internal static ChatCompletionPresetsDbModel InjectPreset()` returning a preset with a fixed id. `ICompletionPresetInjector` is only a marker (not implemented through the interface method).

| Injector | Preset (type) | Output | Notes |
|---|---|---|---|
| `MainCompletionPresetInjector` | Default-Main-Chat-Preset (Main) | free roleplay text, 2048 tokens | The big one: directives (core, agency, NSFW/pacing, prose control, Pathfinder rules, narrative mechanics) then world, lore, five summary tiers, relevant summaries, narrative architecture, characters, last messages, scene tracker, prose guardian, narrative direction, skill-check results, objective, (disabled) reflection, last user message, cohesion enforcer, behavioral instructions |
| `SummaryCompletionPresetInjector` / `SummaryMergerCompletionPresetInjector` | Summarize / SummariesMerge | text | Short-tier summaries of raw messages; merging summaries into higher tiers |
| `SceneTracker...` (`CompletionPresetInjector`, `...Validator`, `...Refiner`) | SceneTracker / SceneTrackerValidator / SceneTrackerRefiner | tracker text; validator = `SceneTrackerValidationResult` | Who/where/when, outfits, expressions: drives avatars |
| `SkillChecksInitiator...` / `SkillChecksDescriptor...` | SkillChecksInitiator / SkillChecksDescriptor | `LLMPathfinderCharactersSkillChecksScene` / text | Which characters roll which skills; description of reactions |
| `DynamicCharacterCreator...`, `DynamicCharacterSheetCreator...` | DynamicCharacterCreation / ...SheetCreation | `Character` / `CharacterSheet` schemas (8196 tokens) | Creates newly discovered characters |
| `DynamicCharacterAvatarPromptIllustration...` | IllustrationPromptInjectionForCharacterAvatar | text | Per-outfit appearance prompt for ComfyUI |
| `NarrativeDirection...`, `NarrativeArchitecture...`, `ProseGuardian...` | chat additions | text | Guidance stored then injected into next main prompt |
| `Reflection...` | Reflection | text | Optional "thinking" |
| `RelevantSummaries...` | RelevantSummaries | `LLMRelevantSummariesResponseDto` | Filters summaries to what matters now |
| `CharacterStatusUpdate...` | CharacterStatusUpdate | `CharacterStatusUpdateLLMResponse` | Diff of slow-changing sheet fields |
| `CharacterRelationshipUpdate...` | CharacterRelationshipUpdate | `CharacterRelationshipUpdateLLMResponse` | Per owner character, changes-only recent interactions, mood and defining moments toward each target |
| `Cohesion/CharactersCohesionEnforcement...` | CharactersCohesionEnforcement | `CharactersCohesionEnforcementResult` | Per-character behavioural decisions for the next reply |
| `Cohesion/ProseValidator`, `ProseEditor`, `StyleValidator`, `StyleEditor` | ProseValidator / ProseEdition / StyleValidator / StyleEdition | validation results / `FindReplaceResultDto` (surgical edits) | Post-reply quality loop; edits are applied through sentence ids (`Common/SentenceSplitter`), never full rewrites |
`SceneAnalyze` and `CharactersAdherence` presets are disabled/legacy (their injector is commented out; ids remain in `StorageConstants`).

## Editing guide
- **New default preset / pipeline step**: (1) `ChatCompletionPresetType` member (new number), (2) `BackgroundQuerySystemTags` member, (3) `StorageConstants.DEFAULT_*` GUID, (4) injector class + registration in `ChatCompletionPresetsDal.Cleanup`, (5) default entry in the `ChatCompletionPresetsMap` seed of `GlobalSettingsDal` and provider `Tags`, (6) `Core` processor + queuer, (7) frontend: type lists in Settings and tag label/`GENERATION_TAGS` if it can rewrite the reply, (8) a plan for existing databases. The seed only runs on empty tables, so add an insert-if-missing step (see how `CharacterRelationshipUpdate` is added in `ChatCompletionPresetsDal.Cleanup` and `GlobalSettingsDal`); chats without a selection for a type fall back to the default of the type in `PromptContextBuilder`.
- **New prompt section**: add the member at the end of `PromptContextFormatTag` (never renumber; the frontend `ALL_FORMAT_TAGS`/`FORMAT_TAG_LABELS` mirror it), implement the builder in `Core/PromptContext`, register it in the element builder factory, then add the element to the relevant default injectors.
- **Changing a prompt wording**: edit the `Directive` text in the injector for new installs *and* tell users to edit the stored preset (or ship a migration). Wording is part of the product's behaviour: validators/editors rely on exact output contracts described in their directives and schemas, so change prompt and schema/DTO together.
- Keep placeholders exactly as the builders expect (`{{item_header}}`, `{{item_description}}`, `{{description}}`); a typo yields literal text in the prompt.
- Directive strings contain adult/NSFW roleplay instructions by design (private local app); keep them in presets, never hard-code prompt text in Core.

Please suggest updates to this file when presets, tags or the selection mechanism change.
