# Storage / Pathfinder (character sheets, per-chat instances, rolls)

The persistence behind the "Pathfinder-style" mechanics: stats and status for characters/personas, per-chat copies that evolve during roleplay, and the dice-roll bookkeeping. Behaviour lives in `../../../CohesiveRP.Core/LLMProviderProcessors/Pathfinder/{SkillChecksInitiator,SkillChecksDescriptor,CharactersMutations}/CLAUDE.md`, `.../DynamicCharacterSheetCreator/CLAUDE.md` and `.../SceneTracker/CLAUDE.md`. Parent: `../CLAUDE.md`.

## Three tables, three lifetimes
| Table | Key / scope | Meaning |
|---|---|---|
| `CharacterSheets` | `CharacterSheetId`, tied to a `CharacterId` **or** a `PersonaId` | **Blueprint**: the canonical sheet (attributes, skills, status effects) edited by the user or created by the dynamic-character saga. Global, outlives chats. |
| `CharacterSheetInstances` | one row per `ChatId`, JSON list of `CharacterSheetInstance` | **Per-chat state**: the copy that mutates as the story unfolds (`CharactersMutations`, status effects). Dies with the chat. |
| `ChatCharactersRolls` | one row per `ChatId` | **Dice bookkeeping**: `CharacterNamesInScene`, `ChatCharactersRolls` (per-character roll history/counters used to pace and bias skill checks), `PlayerDescription` (latest player description the checks were based on). |

## Blueprint -> instance propagation (the key integrity rule)
- Updating a blueprint (`UpdateCharacterSheetAsync`) finds the chats' instances for the same `CharacterId`/`PersonaId` and refreshes those **that are not `IsDirty`**. `IsDirty` means "the story changed this instance"; it is set only by `CharacterStatusUpdateLLMQueryProcessor`. Dirty instances keep their story-driven state and ignore blueprint edits.
- Deleting a blueprint (`DeleteCharacterSheetAsync`) also deletes its instances (`DeleteCharacterSheetInstancesFromCharacterSheetAsync`). Deleting a character or persona cascades to their sheets (`DeleteCharacterSheetFromCharacterAsync` / `...FromPersonaAsync`), which cascades to instances. Keep that chain intact when adding owners.
- Chat deletion must remove the instances row and the rolls row (workflows doc).

## DAL contracts and gotchas
1. `UpdateCharacterSheetsInstanceAsync` **replaces the whole instance list** (clear + AddRange) and returns false when the chat has no row; it does not create. Callers must pass the full, freshly read list, so two concurrent mutators lose updates (same JSON last-writer-wins as elsewhere). Only the overridable list is replaced; system fields are refreshed.
2. Instances are matched to characters by name in several processors (first match wins, see CharactersMutations doc); the DAL itself keys by `CharacterId`/`PersonaId`.
3. Several read helpers take `Func<T,bool>` and filter **in memory** after loading the table: fine at current scale, avoid on hot paths.
4. `GetCharacterSheetByCharacterIdAsync` returns the first match; one sheet per character is assumed.
5. Fail-soft returns (null/false + GUID log). The instance update's catch swallows without logging.
6. Seeding/defaults: none here; a missing instance row means the chat never had sheets generated (the dynamic sheet creator or chat creation produces them).

## Editing guide
- New sheet field: add to `CharacterSheet` (JSON) and decide whether it belongs to the blueprint, the instance, or both; check the propagation rule so dirty instances do not lose or ignore it unexpectedly.
- New roll counter: `ChatCharacterRolls` JSON; read by SkillChecksInitiator, written after checks resolve.
- New owner type for sheets: extend the cascade deletes and the propagation matching.
