# CohesiveRP.Core/Lorebooks

Lorebooks ("world info") are collections of lore entries that are injected into the prompt **only when relevant**, so large worlds fit in a small context. This folder handles **importing** them from the community formats; the conversion to CohesiveRP's own model is in `../DtoConverters/LorebookDtoConverter.cs`, and the runtime evaluation is in `../PromptContext/Builders/LoreByKeywords`.

## Import side (this folder)
- `ILorebook`: marker interface for something loadable as a lorebook.
- `Loaders/LorebookLoader`: entry point with two overloads, from an **image** (a character card whose embedded `character_book` is extracted) or from **file text** (standalone lorebook JSON). Only CCv3 is supported today (`// TODO: try other formats`).
- `Loaders/CCv3/CCv3LorebookLoader`: deserializes `CCv3Lorebook` (standalone; SillyTavern-style world-info export: `entries` is a dictionary keyed by uid with many extension fields such as `Keys`/`Key`, `SecondaryKeys`/`KeySecondary`, `Selective`, `SelectiveLogic`, `Sticky`, `Cooldown`, `Delay`, `Depth`, `Probability`, `Vectorized`, `Position`...) or reads `CCv3CharacterCard.Data.CharacterBook` (a `CCv3CharacterLorebook`, the simpler spec-level book embedded in cards). The duplicated field names (`Keys`/`Key`...) exist because exporters disagree; the converter merges both.
- `BusinessObjects`: the DTOs for those formats. Keep names and casing as in the external formats.
- Used by `Core.WebApi/Workflows/Lorebooks/ImportLorebookWorkflow` (file or card image; the image becomes the lorebook avatar) and `Characters/ImportNewCharacterWorkflow` (embedded book of a character card).

## Mapping into CohesiveRP (`DtoConverters/LorebookDtoConverter`)
- Standalone book -> near 1:1 into `LorebookDbModel`/`LorebookEntry` (selective logic maps to `KeysEvaluationLogicGate` Main/AND/OR, both key-field variants merged).
- Character-embedded book -> fields the spec lacks get defaults: depth 4 (messages scanned), sticky 3 messages, cooldown 0, delay 0, `ExcludeRecursion = true`, entry name = first key, 100% probability.
- Each entry receives a fresh `EntryId` (GUID); lorebooks have their own `LorebookId`.

## Runtime semantics (so you know what the imported fields mean)
- A chat holds `LorebookIds` (picked by the user + the character's `InherentLorebookIds` copied at chat creation).
- `PromptContextLoreByKeywordsBuilder` runs on every prompt that includes the `LoreByKeywords` element. For each entry (excluding `OnlyTriggeredByRecursion`) it scans recent messages (since the last player message, otherwise `Depth`), skipping disabled entries, `Delay` (minimum total messages), entries without keys; `Constant` entries always trigger; otherwise keys/secondary keys are matched by the gate logic with case-sensitivity and whole-word options.
- **Sticky / cooldown** persistence: per chat a `LorebookInstance` stores `LorebookStateEntry` rows (`RemainingStickeyAmount`, `RemainingCooldownAmount`, `LinkedMessageId`). The builder re-adds sticky entries even if no key matches now and removes entries in cooldown; it passes newly triggered entries through its `TrackedLoreEntitesShareableContext` link; `MainLLMQueryProcessor.ProcessCompletedQueryAsync` then creates missing instances, decrements counters once per AI reply, deletes expired entries and records new ones (deduplicated per message + entry).
- Not implemented yet (TODOs in the builder): insertion order, vectorized/semantic matching, position-in-prompt (CohesiveRP composes prompts from presets), token budget (`IgnoreTokensBudget`), probability, regex (`UseRegex` is stored but not evaluated), recursion.
- `LoreByQuery` is the planned LLM-driven alternative (relevance by query instead of keywords).

## Editing guide
- To support a new input format: add DTOs + loader returning `null` on mismatch, call it from `LorebookLoader`, and add a converter case in `LorebookDtoConverter`.
- To add a field to entries: `LorebookEntry` (Storage) -> converter -> builder semantics -> UI lorebook editor, and keep unsupported fields stored so they round-trip.
- Please suggest updates to this file when lorebook behaviour changes.
