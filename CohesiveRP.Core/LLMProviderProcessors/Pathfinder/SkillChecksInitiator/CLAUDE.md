# LLMProviderProcessors/Pathfinder/SkillChecksInitiator

The **skill-check ("dice") system**: before the reply, an LLM decides *which characters attempt what* from the player's last message and the scene, then **the backend rolls the dice**, so outcomes are not decided by the writer model. The results are injected into the `main` prompt as already-resolved performance levels ("X's Charisma performed badly / succeeds against Y"). Goal: variability, consequences, and characters that can fail or resist, while keeping the narrative LLM in charge of prose only. Vocabulary is Pathfinder/D&D-like (`PathfinderSkills` and `PathfinderAttributes` in Common, values stored on `CharacterSheet`).

Files: `SkillChecksInitiatorLLMQueryProcessor` (this folder, ~770 lines); sibling folders `../SkillChecksDescriptor` (disabled "describe the result" step), `../CharactersMutations` (post-reply character status update). Prompt side: `PromptContext/Builders/Pathfinder` (`SkillChecksInitiatorBuilder` = instructions, `SkillChecksResultsBuilder` = injection of results). Storage: `Pathfinder/ChatCharactersRolls` and `Pathfinder/CharacterSheetInstances` (see `Storage/DataAccessLayer/CLAUDE.md`).

## End-to-end flow
```
user message -> [queued before main] skillChecksInitiator (preset: SkillChecksInitiator, strict JSON)
   LLM answer: LLMPathfinderCharactersSkillChecksScene { AllCharactersByName[], Actions[] }
      Action = { CharacterName, ActionCategory(=PathfinderSkills), Bonus, Reasoning,
                 CharactersWhoCanResist[], ReactionWhenFailing / WhenSucceeding }
   -> processor waits for the sceneTracker, validates, rolls dice, stores ChatCharactersRolls
main prompt: SkillChecksResultsBuilder turns stored rolls into text -> LLM writes the scene accordingly
after main: MainLLMQueryProcessor decrements freeze/injection turns of each roll
UI: ChatRolls panel displays the same rolls (and counter-rolls) from the ChatCharacterRolls endpoint
```

## Processor behaviour (`ProcessCompletedQueryAsync` -> `HandlePathfinderSkillRollsAsync`)
1. **Failure of the LLM call/parse** -> back to `Pending`, `RetryCount++` (JSON must match the DTO).
2. **Waits for the scene tracker**: polls pending/processing queries every 2 s (max 2 min) until no `sceneTracker` query is running, so character names in the scene are consistent with the tracker and a chat is not rolled twice mid-update. The rolls are processed only if the pending list is not made up solely of scene-tracker queries (an odd guard; this query itself normally keeps it true).
3. **Characters in scene**: `CharacterNamesInScene` is overwritten with `AllCharactersByName` (the scene list the LLM saw). Used later to purge rolls of characters who left.
4. **Ensures sheet instances**: for every character of the chat and the persona a `CharacterSheetInstance` exists (spawned from the blueprint `CharacterSheet`; corrupted/blank ones are reset). Characters without a blueprint get nothing, and unknown names get a **dummy "average" instance** (first name only) so they can still resist.
5. **No actions** -> clears `PlayerDescription` and finishes OK.
6. **Group actions by character** (lower-cased name): actions sharing a skill are merged into one `SkillCheckQuery` (several *guides* = reasonings and reactions; resisting characters are accumulated). Unknown skill names are skipped.
7. **`ProcessSkillCheckQueriesAsync`** per character and query, against that character's existing `ChatCharacterRolls`:
   - **New roll** (no roll yet for that skill): `Value` = `GenerateNewRoll...` (below), `NbRemainingInjectionTurns = 1`, `NbRemainingRollFreeze = random 1..3` (the roll "sticks" for a few turns so a character has momentum rather than re-rolling every message), counter-rolls generated.
   - **Existing roll, still injectable**: guides rolled over (oldest dropped, at most ~5 kept), new ones appended.
   - **Existing roll, injection exhausted**: guides replaced, injection turns reset to 1.
   - Freeze exhausted (`<= 0`) -> a **new value is rolled**; otherwise the old value is reused.
   - Scene character list and counter-rolls are refreshed every time.
8. **Cleanup**: remove rolls of characters no longer in scene (or without sheet instance), drop rolls with `NbRemainingInjectionTurns <= 0`, drop characters without rolls, persist. The player description is reset each time.
9. Failures inside step 7/8 are **swallowed** (the query still completes): the turn proceeds without (some) rolls rather than blocking the reply.

## The dice
- Value = d20. Natural 1 -> 1 and natural 20 -> 20 (always "critical", ignoring modifiers). Otherwise `clamp(2..19, d20 + bonus + modifier)` where `bonus` (situational, from the LLM) is clamped to `-2..+4` and `modifier` comes from the character sheet value of that skill/attribute: sheet values (default 10 when missing) map to modifiers `-8..+6` (skills) / `-8..+7` (attributes) in `GetModifierFromSkillAsync` / `...Attribute...` (thresholds like >=12 -> +1, >=14 -> +2, >=16 -> +3, >=18 -> +4, >=20 -> +5; <10 negative).
- **Counter-rolls**: only for characters the LLM flagged in `CharactersWhoCanResist` for that action, and only for some skills: Deception <-> Discernment, Charisma/Intimidation <-> Willpower, Stealth/Thievery <-> Perception. Others have no opposed check.
- Characters with no sheet are treated as average (modifier 0).

## How results reach the prompt (`SkillChecksResultsBuilder`)
Only rolls with `NbRemainingInjectionTurns > 0` are injected, grouped per character under `<pathfinder_characters_rolls>`. Performance bands of `Value + Bonus`: <=1 Terrible, <=9 Bad, <=12 Average, <=19 Good, 20+ Excellent, rendered through per-skill phrases. With counter-rolls the text compares `(Value+Bonus) - counterRoll`: `<=0` the character **FAILS** against the resister, otherwise **SUCCEEDS**; the player's reactions are never described ("never decide for the player"). Definitions of only the skills currently in play are appended. The Sex skill has its own phrasing tables.

## Interactions to keep in mind
- **Swipe** (`SwipeMessageWorkflow`) adds back one freeze and one injection turn to every roll so the regenerated reply sees the *same* rolls; it does not re-run this step. **Delete message** clears all rolls (`GetChatCharacterRolls`/delete flows). Anything that adds a roll counter must be reconciled there.
- The UI's `ChatRolls` shows the same data, computing counter-roll display from the sheet instances; characters without sheets get a synthetic average sheet (`Core.WebApi/Workflows/CLAUDE.md`).
- Character status updates (`../CharactersMutations`) change slow-moving sheet fields after replies; sheet values are the long-term source of modifiers, so they indirectly change future rolls.
- Disabled steps: `../SkillChecksDescriptor` (LLM describing outcomes) is intentionally off; do not enable without re-checking that it does not duplicate `SkillChecksResultsBuilder`'s algorithmic text.

## Known rough edges (verify before relying)
- `SkillChecksResultsBuilder` writes `</skills_definition>` where the **opening** tag should be (first line of the definitions block): the prompt contains two closing tags. Harmless to most models but wrong XML.
- Prompt text and result phrases assume a female actor ("her skill") in places.
- Randomness uses `Random(DateTime.Now.Millisecond)` after a 15 ms delay to avoid identical values; a shared/seeded `Random` would be cleaner.
- `FindCharacterSheetInstanceFromCharacterName` is duplicated (also in `Storage/Utils/Characters/CharacterSheetInstanceHelper`); name matching is first/last/full name, case-insensitive, so two characters sharing a first name collide.
- The class mixes parsing, sheet-instance repair, dice rules and persistence; extract the dice (modifier tables) and the sheet-instance repair before adding rules.
- A comment block in the code (French) records the long-term idea: keep the last ~3 reasonings per skill and the dice results for ~20 messages. That memory is not implemented beyond the guide roll-over above.

## Editing guide
- **New skill**: append to `PathfinderSkills` (Common) -> update `SkillChecksInitiator` preset text and schema, `SkillChecksResultsBuilder` definitions and phrase tables, the frontend sheet form lists and the `ChatRolls` display, and decide whether it has a counter attribute in `GenerateCounterRollsForCharactersInSceneAsync`.
- **New attribute / counter-roll pairing**: `PathfinderAttributes` + modifier mapping + counter-roll switch + `CharacterSheet` + UI.
- **Rebalancing**: modifier tables and the bonus clamp are the only levers; keep nat 1/20 as absolute outcomes so the story keeps its variance.
- Any change to the LLM answer DTO must be mirrored in the preset's JSON schema (`Storage/.../SkillChecksInitiatorCompletionPresetInjector`) and handled for existing databases (see the presets doc).

Please suggest updates to this file when the dice rules, roll lifecycle or prompt injection change.
