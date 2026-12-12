# Storage / Pathfinder (character sheets, per-chat instances, rolls)

The persistence behind the "Pathfinder-style" mechanics: stats and status for characters/personas, per-chat copies that evolve during roleplay, and the dice-roll bookkeeping. Behaviour lives in `../../../CohesiveRP.Core/LLMProviderProcessors/Pathfinder/{SkillChecksInitiator,SkillChecksDescriptor,CharactersMutations}/CLAUDE.md`, `.../DynamicCharacterSheetCreator/CLAUDE.md` and `.../SceneTracker/CLAUDE.md`. Parent: `../CLAUDE.md`.

## Three tables, three lifetimes
| Table | Key / scope | Meaning |
|---|---|---|
| `CharacterSheets` | `CharacterSheetId`, tied to a `CharacterId` **or** a `PersonaId` | **Blueprint**: the canonical sheet (attributes, skills, status effects) edited by the user or created by the dynamic-character saga. Global, outlives chats. |
| `CharacterSheetInstances` | one row per `ChatId`, JSON list of `CharacterSheetInstance` | **Per-chat state**: the copy that mutates as the story unfolds (`CharactersMutations`, status effects). Dies with the chat. |
| `ChatCharactersRolls` | one row per `ChatId` | **Dice bookkeeping**: `CharacterNamesInScene`, `ChatCharactersRolls` (per-character roll history/counters used to pace and bias skill checks), `PlayerDescription` (latest player description the checks were based on). |

## Relationship state on the instance
`CharacterSheetInstance` carries per-chat state that is not part of the sheet, so it is never copied from or overwritten by a blueprint:
- Presence: `IsPresentInScene`, `LastSeenInSceneMessageId`, `EnteredSceneAtMessageId`, maintained by `SceneTrackerPostProcess`. An exit is confirmed after `PRESENCE_EXIT_MESSAGE_DISTANCE` messages without a sighting, counted on real messages so running the update twice for the same message changes nothing.
- Relationships: `RelationshipMemories` (this character's own view of each other character or of the persona, keyed by `TargetCharacterId` / `TargetPersonaId`, never by instance id) and `LastRelationshipCheckMessageId`. Each memory holds recent interactions, an older summary, a latent mood and defining moments (each with an age in updates, used for its score). There is no pinning. Old rows load with these fields empty, so no migration is needed.

## Blueprint -> instance propagation (the key integrity rule)
- Updating a blueprint (`UpdateCharacterSheetAsync`) finds the chats' instances for the same `CharacterId`/`PersonaId` and refreshes those **that are not `IsDirty`**. `IsDirty` means "the story changed this instance"; it is set only by `CharacterStatusUpdateLLMQueryProcessor`. Dirty instances keep their story-driven state and ignore blueprint edits.
- Deleting a blueprint (`DeleteCharacterSheetAsync`) also deletes its instances (`DeleteCharacterSheetInstancesFromCharacterSheetAsync`). Deleting a character or persona cascades to their sheets (`DeleteCharacterSheetFromCharacterAsync` / `...FromPersonaAsync`), which cascades to instances. Keep that chain intact when adding owners.
- Chat deletion must remove the instances row and the rolls row (workflows doc).

## DAL contracts and gotchas
1. **Write instances through `MutateCharacterSheetInstancesAsync(chatId, mutator)`.** It takes a per-chat lock, reads the row, runs the mutator (return true to save), then saves, so concurrent writers cannot overwrite each other. The mutator may await reads of other tables but must not call another write method for the same chat (the lock is not re-entrant) and must not wait on slow work such as an LLM call. It returns true only when the row was saved, so a writer that must tell "row missing" from "nothing to save" sets a local flag inside the mutator. `UpdateCharacterSheetsInstanceAsync` still exists, takes the same lock, and **replaces the whole instance list** (clear + AddRange); it returns false when the chat has no row and does not create. A caller that read the row earlier and saves it through this method can still overwrite a newer save, so new code uses the mutator. Only the overridable list is replaced; system fields are refreshed. The blueprint propagation (`CharacterSheetsDal`) and `DeleteCharacterSheetInstancesFromCharacterSheetAsync` go through the mutator, one chat at a time (the delete only cleans the first matching chat, a known limitation).
2. Instances are matched to characters by name in several processors (first match wins, see CharactersMutations doc); the DAL itself keys by `CharacterId`/`PersonaId`.
3. Several read helpers take `Func<T,bool>` and filter **in memory** after loading the table: fine at current scale, avoid on hot paths.
4. `GetCharacterSheetByCharacterIdAsync` returns the first match; one sheet per character is assumed.
5. Fail-soft returns (null/false + GUID log). The instance update's catch swallows without logging.
6. Seeding/defaults: none here; a missing instance row means the chat never had sheets generated (the dynamic sheet creator or chat creation produces them).

## Editing guide
- New sheet field: add to `CharacterSheet` (JSON) and decide whether it belongs to the blueprint, the instance, or both; check the propagation rule so dirty instances do not lose or ignore it unexpectedly.
- New roll counter: `ChatCharacterRolls` JSON; read by SkillChecksInitiator, written after checks resolve.
- New owner type for sheets: extend the cascade deletes and the propagation matching.
