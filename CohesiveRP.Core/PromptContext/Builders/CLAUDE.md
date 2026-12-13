# PromptContext/Builders

One class per `PromptContextFormatTag`. Each builder renders **one element** of a preset's prompt. `PromptContextBuilder` concatenates every enabled element, in preset order, into a single `system` message. Read `../CLAUDE.md` first for the catalogue table and the `ShareableContextLink` idea. This file covers the rules that every builder must respect and the places where editing one tends to break something else.

## The business idea
A preset (`ChatCompletionPresetsDbModel.Format`) is a user-editable ordered list of elements. The user decides *which* pieces of context appear and in *what order*, and may edit the per-element template (`Options.Format`). The builders only supply the *content*. Consequences:
- A builder never decides its position, wrapper or labelling beyond what the template does not control. Hardcoded XML-ish wrappers (`<history>`, `<instructions>`, `<message>`) are part of the prompt contract with the LLM. Changing them changes model behaviour for every user.
- A builder that cannot contribute returns `(null, link)`, never throws, so the rest of the prompt still builds. Exception: the "to summarize" builders (below) throw on purpose.
- Elements are glued with `StringBuilder.Append`, no separator. Each builder owns its own trailing newline.

## Contract (IPromptContextElementBuilder)
- `BuildAsync()` returns `(string text, IShareableContextLink link)`.
- The `link` is the only channel back to the processor. The processor reads it *after* the LLM replies (e.g. which message ids a summary covered, which lore entries were tracked, which character ids a status update targets). Always return a link, even when `text` is null, with `LinkedBuilder = this`.
- `PromptContextElementBuilderFactory` maps `PromptContextFormatTag` to builder, handing each the element, global settings, chat, the `BackgroundQueryDbModel`, the query tag, the persona and the chat's characters. A new tag needs: enum value, builder, factory case, and (if the tag is selectable in the UI) a frontend preset-editor entry. See `docs/ADDING-A-PIPELINE-STEP.md`.
- Two different maps exist and must stay consistent: `PromptContextBuilderFactory` (query tag to `ChatCompletionPresetType`, i.e. which preset the chat uses) and `PromptContextElementBuilderFactory` (element tag to builder). Adding a query tag touches the first; adding an element touches the second.

## Template placeholders
`Options.Format` is a free template. The builders only know these placeholders:
| Placeholder | Meaning |
|---|---|
| `{{item_description}}` | Where the builder inserts each item (message, summary, character...). Repeated per item in list builders, once in single-block builders. |
Macros `{{user}}` / `{{char}}` (see `../Utils/MacrosPromptUtils.cs`, `InjectMacros`) are substituted at the end using the persona name and the **first** character of the chat. In group chats `{{char}}` is therefore always character #1. Do not rely on it for multi-character logic.

If a template lacks `{{item_description}}`, `Replace` silently does nothing and the element renders without its data. That is a preset authoring error, not a code error, so it is not detected.

## Message-window builders (the part with real rules)
Three builders read chat history and they differ deliberately:
- **LastXMessages**: the last X messages for the *main* generation. Excludes nothing by summary status. X comes from the element options.
- **LastUnsummarizedMessages**: messages not yet absorbed by a summary. Used where the summaries and the raw tail must not overlap, to avoid the model seeing the same event twice (once as summary, once as raw). If you change what counts as "summarized", you must change the summary service's bookkeeping too (`Services/Summary`).
- **LastXMessagesToSummarize**: the *input* to a summary query. Needs a `contextLinkedId` (the query's `LinkedId` = the message at which summarization was triggered) and **throws** when the id is missing from hot messages or too few messages exist. The throw is intentional: the processor catches it, and the query is dropped/retried instead of producing a summary of the wrong window. It also hardcodes an `<instructions>` block that tells the model to prioritise User messages while keeping character events. Treat that text as prompt design, not boilerplate.
- Messages render as `{SourceType}:\n<message>{Content}</message>`. `SourceType` is User/Character/etc., so the model can tell speakers apart. Keep that shape; the Cohesion/validator processors and the response parsers assume it.

## Summary builders (tier chain)
Summaries have tiers: short → medium → long → extra → overflow. Two families of builders:
1. **Reading builders** (`Summary/PromptContextSummary{Short,Medium,Long,Extra}TermBuilder`): inject already-computed summaries of one tier into the main-style prompts. They return null when the tier is disabled, empty or the chat has none.
2. **Merge builder** (`OverflowingSummariesToSummarize/PromptContextSummarizeSummariesBuilder`): the input of a "merge tier N into tier N+1" query. Mapping by query tag:
   | Query tag | Reads from | Size threshold read from |
   |---|---|---|
   | shortSummary | ShortTermSummaries | Short.MaxShortTermSummaryTokens |
   | mediumSummary | ShortTermSummaries | Medium.SummarizeLastXTokens |
   | longSummary | MediumTermSummaries | Long.SummarizeLastXTokens |
   | extraSummary | LongTermSummaries | Extra.SummarizeLastXTokens |
   | overflowSummary | ExtraTermSummaries (+ existing overflow summaries appended) | Overflow.SummarizeLastXTokens |
   An unknown tag throws `Unhandled tag`. Adding a tier means a new case here, a new reading builder, a new settings block and a new tag.
- `RelevantComputedSummariesOnly` feeds the `relevantSummaries` step: the model picks which summaries matter, and the link carries ids so the processor can resolve them.

## Other builder families (brief; see `../CLAUDE.md` for the table)
- Pathfinder (`SkillChecksInitiator/Descriptor/Results`, `CharactersMutations`, `RelevantCharacters`): their output shape is consumed by `Pathfinder/*` processors. Keep the XML tags stable.
- `Pathfinder/CharactersInSceneResolver` decides which characters are in the scene (scene tracker `CharactersAnalysis` names, falling back to the rolls' names only when no tracker content exists, capped at 3). `RelevantCharacters` and `CharacterRelationships` both use it so they always describe the same characters. The latent mood and last interaction are no longer rendered by `RelevantCharacters`, `CharacterRelationships` owns them.
- Cohesion (`CharactersCohesionEnforcer`, `ProseValidationEdition`, `StyleValidationEdition`) and ChatAdditions (`NarrativeArchitecture/Direction`, `ProseGuardian`): paired builder + `*Instructions` builder, so the instructions text can be swapped by preset without touching data rendering.
- Lore (`LoreByKeywords` with `TrackedLoreEntitesShareableContext`, `LoreByQuery`): the keyword builder records which entries it injected so the processor/UI can show or persist them.
- `Illustrator/MainCharacterAvatar`, `CharacterCreation`, `CharacterSheetCreation`: used by dynamic-character and ComfyUI flows. Their JSON schema comes from the preset's `JsonSchemaDocument`.

## Known bugs and rough edges (documented, not fixed)
- `Pathfinder/SkillChecksResultsBuilder` writes `</skills_definition>` where the *opening* tag belongs.
- `Summary/PromptContextRelevantComputedSummariesOnlyBuilder` puts **short-term** summary ids in its link regardless of what it rendered, so the processor may resolve the wrong set.
- The non-overflow merge path of `PromptContextSummarizeSummariesBuilder` skips `InjectMacros`; the overflow path applies it.
- `{{char}}` is always the first chat character.
- The factory returning null for an unknown tag only logs and skips the element, so a typo'd tag quietly removes that part of the prompt.

## Editing guide
- Changing wording of a hardcoded block: check which processor parses the model's reply for that preset type (`LLMProviderProcessors/*`), then the parser in `CohesiveRP.Common`.
- Adding a link payload: define the link class next to the builder (`BusinessObjects/`), and cast it in the consuming processor. A wrong cast type yields null, not an exception.
- Never read the DB from a builder for data the factory already passes in (chat, persona, characters). That repeats lookups per element.
- Test by building the preset's prompt for a real chat and reading `logs/prompts` (the provider service logs every payload).
