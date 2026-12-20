# CohesiveRP.Core/PromptContext

Builds the prompt sent to the LLM for **every** background query. The key design decision: prompts are not hard-coded. They are assembled from a user-editable **ChatCompletionPreset** (stored in Storage, edited in the UI "Completion Presets" tab) as an ordered list of *elements*, each of which maps to an element builder in this folder.

## How a prompt is built

```
BackgroundQuery tag --(PromptContextBuilderFactory)--> PromptContextBuilder(ChatCompletionPresetType)
   chat.SelectedChatCompletionPresets[type] -> ChatCompletionPreset
   preset.Format.OrderedElementsWithinTheGlobalPromptContext  (only Enabled elements, in order)
       -> PromptContextElementBuilderFactory.GenerateBuilderAsync(element.Tag) -> IPromptContextElementBuilder.BuildAsync()
          returns (text, IShareableContextLink)
   all texts are concatenated into ONE system message
   => PromptContext { Messages, MaxTokensToGenerate, JsonSchemaName/Document, ShareableContextLinks }
```

- A chat must have a preset selected for the preset type of the query, otherwise `BuildAsync` returns `null` and the processor's `InitializeAsync` fails (query -> `Error`). Missing builders for a tag are logged and skipped; an unhandled `PromptContextFormatTag` throws.
- `element.Options.Format` is a per-element template with placeholders (`{{item_description}}`, `{{description}}`, `{{messages_after_last_scene_tracker}}`, `{{last_scene_tracker}}`, `{{suggestions}}`...). Builders produce the *data*, the preset author controls the *wording*. When you add a placeholder, document it in the UI preset editor.
- `PromptContextBuilder` lives in namespace `...PromptContext.Summary` and most builders in `...Builders.Directive` (historical). Namespaces are not a reliable guide to what a class does.
- Macros: `MacrosPromptUtils.InjectMacros` replaces `{{user}}` / `{{char}}` (and variants from `Constants`) with the persona name and the **first** character of the chat (resolved with `CharacterUtils.GetFull*NameFromContext`). Other SillyTavern macros (`random`, `setvar`, `roll`) are documented as TODO.
- Output is OpenAI-chat shaped (`IPromptMessage` roles). `Services/LLMApiProvider` converts it to the provider payload; `GetPromptByChatIdWorkflow` uses the same builders to let the UI preview any prompt without calling an LLM.

## ShareableContextLink: builder -> processor channel

Each builder returns a link whose `Value` carries what it decided to include: message ids, summary ids, the last message id covered by the scene tracker, tracked lorebook entries, characters being checked... The processor that owns the query reads it back with `ShareableContextLinks.FirstOrDefault(f => f.LinkedBuilder is XBuilder)` once the LLM answered. This is what makes e.g. "mark exactly the messages that were summarised as summarised" possible even though prompt building and result handling are separated in time. Consequences:
- One builder type should appear at most once per preset (lookups take the first).
- If you change the shape of `Value`, update the consuming processor (search for `LinkedBuilder is <Builder>`).

## Builder catalogue (`Builders/`, tag = `PromptContextFormatTag`)

| Folder | Purpose / notable behaviour |
|---|---|
| `Directive`, `BehavioralInstructions`, `World`, `CurrentObjective` | Static-ish preset text blocks with macro injection. |
| `LastXMessages`, `LastUserMessage`, `LastUnsummarizedMessages`, `LastXMessagesToSummarize`, `LastAIReply` (`LastAIMessageSentences`) | Message windows. `LastXMessages` deliberately skips the newest message when it is the user's (that one is handled by `LastUserMessage`). `LastXMessagesToSummarize` picks the chunk past the reserved raw tail and exposes ids for summary marking. `LastAIMessageSentences` renders the last AI reply as `[S1] sentence` lines (with `[LOCKED]` dialogue) for the cohesion validators; ids must match `Common/Utils/SentenceSplitter`. |
| `Summary` (`Short/Medium/Long/ExtraTerm`, `RelevantComputedSummariesOnly`), `OverflowingSummariesToSummarize` | Inject each summary tier. Tier builders emit nothing when the LLM-computed "relevant summaries" blob exists. `SummarizeSummariesBuilder` prepares the chunk to merge for the tag (medium/long/extra/overflow), at least 2 entries, and for overflow also injects the existing overflow summary. |
| `LoreByKeywords`, `LoreByQuery` | Lorebook injection. Keyword evaluation, sticky and cooldown rules are in `Lorebooks/CLAUDE.md`. `LoreByKeywords` exposes `TrackedLoreEntitesShareableContext` so `MainLLMQueryProcessor` can persist sticky/cooldown state. |
| `Pathfinder/RelevantCharacters`, `DirectCharactersDescription` | Character context. `DirectCharactersDescription` also fills `{{character_personality}}` and `{{character_scenario}}` (each wrapped in its own xml tag, omitted when blank). `RelevantCharacters` renders the **chat's `CharacterSheetInstance`** (live state) via reflection over `CharacterSheet` JSON property names as XML tags, with manual rendering for kinks, effects (with expiry wording), wounds, attributes/skills. Adding a property to `CharacterSheet` automatically adds a tag unless it is in the skip list; sensitive/structured ones are handled by hand. |
| `Pathfinder/CharacterRelationships` | `CharacterRelationships` element: the private feelings and memories (`RelationshipMemories`) of the characters in the scene. Same scene as `RelevantCharacters` (shared `Pathfinder/CharactersInSceneResolver`, capped at 3 characters). Only memories whose owner is in the scene and whose target is in the scene or is the persona (always present). Entry window = fewer than 3 narrator replies (`MessageSourceType.AI`, counted among the hot messages after `EnteredSceneAtMessageId`, no stored counter): every pair involving the entering character gets, in both directions, the latent mood, the older interactions summary (`earlier_history`), the latest interaction (with its story date in an `at` attribute) and the top 3 defining moments (each with its story date). A defining moment whose text equals the latest interaction is shown once, with the interaction. With `LogVerbosity` set to `Verbose`, each build logs whether it injected something or why nothing was eligible. Otherwise each in-scene pair gets only its top 2 defining moments, no mood. Each view is its own xml block under its owner. One character budget (about 4 characters per token); when over, trims older summaries, then moods, then latest interactions, then defining moments from the lowest score. Format placeholder `{{relationships}}`. Placed right after `RelevantCharacters` in the main preset. |
| `Pathfinder/SkillChecksInitiator`, `SkillChecksResults`, `SkillChecksDescriptor` | Instruction for the initiator query; injection of already-rolled results into the main prompt (only the skills relevant right now, success/failure inferred algorithmically, never narrating the player's reaction); descriptor instructions. |
| `Pathfinder/CharactersMutations` | `CharacterStatusUpdate` instructions: snapshot of ONLY the fields the task may change plus an explicit `<characters_to_check>` scope list, built from the `CharacterStatusUpdateLinks` stored in the query `LinkedId`. `CharacterRelationshipUpdate` instructions: one owner character, its targets, the window of messages and its current relationship memories, built from the `CharacterRelationshipUpdateLinks` in `LinkedId`. |
| `SceneTracker`, `SceneTrackerInstr`, `SceneAnalyzerInstr` | Current tracker injected into prompts; instructions for generating/refining it (messages since the last user message + previous tracker + validator suggestions). `SceneAnalyzerInstr` is legacy. |
| `Cohesion` | `CharactersCohesionEnforcer`, `ProseValidationEdition`, `StyleValidationEdition` builders feed the cohesion processors. |
| `ChatAdditions` | Instruction builders and injection builders for ProseGuardian, NarrativeDirection (injected only while `InjectInMainPrompt`), NarrativeArchitecture. |
| `Reflections` | Injects the stored reflection. |
| `CharacterCreation`, `CharacterSheetCreation`, `Illustrator/MainCharacterAvatar` | Data for the auto-character chain; they read the originating interactive input / character id from the query `LinkedId`. |

## Adding or changing a builder
1. Add a value to `PromptContextFormatTag` (Storage), implement `IPromptContextElementBuilder` in a new folder here, add a case in `PromptContextElementBuilderFactory`.
2. Return `(string.Empty/null, link)` rather than throwing when data is missing (new chats legitimately have no summaries, tracker, rolls...).
3. Always run text through `InjectMacros(persona, firstCharacter)` and honour `promptContextFormatElement.Options.Format`.
4. Expose in the UI preset editor and add it to the default presets in Storage if it should be on by default.
5. Mind prompt size: summaries and message windows are bounded by `GlobalSettings.Summary` values; do not add unbounded history.
Please suggest updates to this file when builders are added/renamed.
