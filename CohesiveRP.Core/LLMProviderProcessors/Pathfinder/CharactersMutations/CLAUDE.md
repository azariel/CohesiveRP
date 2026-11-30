# Pathfinder/CharactersMutations

**How a character's living state changes over a long roleplay**: wounds, magical effects, body status, goals, relationships, mood, recent events, profession. The roleplay has no turn-by-turn stat sheet editor: instead, every few messages a low-priority LLM call reads what happened and returns *diffs* that are applied to the chat's `CharacterSheetInstance`. Parent docs: `../../CLAUDE.md` (pipeline), `../SkillChecksInitiator/CLAUDE.md` (dice use the same sheets), `../../SceneTracker/CLAUDE.md` (who triggers this).

## Blueprint vs instance (the integrity rule)
- `CharacterSheet` (per character/persona) is the **blueprint**, edited by the user.
- `CharacterSheetInstance` (per chat) is the **living copy** that mutations change.
- Editing a blueprint (`CharacterSheetsDal.Update`) **propagates to every chat's instances that are not `IsDirty`**. A status update sets `IsDirty = true` on every instance it *checked* (even with no change), which permanently shields that chat's copy from later blueprint edits: this protects accumulated story state. The price: after the first status update, blueprint edits no longer reach that chat. There is no "reset to blueprint" today.
- Only the fields listed below are mutable here; physical description, skills and attributes are never touched by this feature.

## Trigger (decided in `SceneTracker/SceneTrackerPostProcess`)
A `characterStatusUpdate` (Lowest priority; depends on main, cohesion, reflection, summaries, tracker, skill checks) is queued per presence cycle. `LinkedId` is a `CharacterStatusUpdateLinks` JSON with `Targets[]` (sheet instance id, `LastStatusCheckMessageId`, `LastConfirmedAbsentMessageId`). Thresholds are in `BusinessObjects/CharacterStatusUpdateConstants` (both 5, TODO configurable): `RECENT_ACTIVITY_STABILITY_WINDOW` and `CHARACTER_STATUS_UPDATE_MESSAGE_THRESHOLD`. See the SceneTracker doc for the presence rules.

## Prompt (`PromptContextCharacterStatusUpdateBuilder`, under `PromptContext/Builders/Pathfinder/CharactersMutations`)
Placeholders: `{{characters_to_check}}` (explicit scope list), `{{messages_since_last_status_check}}`, `{{current_story_datetime}}` (from the scene tracker), `{{characters_current_status}}` (JSON snapshot of **only the mutable fields**).
- **Window**: from `max(lastStatusCheck, lastConfirmedAbsent) + 1` of the *earliest* target (batches share one window), to `count - 5`. The newest 5 messages are always excluded because the user may still swipe or edit them; a later cycle sees them once stable.
- The link value carries the checked instance ids and `LastIncludedMessageId`, which becomes each instance's new checkpoint (not the last message of the chat).

## Processor (`CharacterStatusUpdateLLMQueryProcessor`)
Response `CharacterStatusUpdateLLMResponse { characterUpdates[] }` with add/remove lists per field. Rules applied:
- **Scope**: only instances in the link are touched; updates for other names are ignored (and counted in a log line to measure how often the model ignores scope). Name matching is first / last / full name, case-insensitive (`FindInstanceByName`, duplicated from the SceneTracker processor, TODO to share).
- **Effect lists** (`MagicalEffects`, `BodyStatus`, `Wounds`, items `{content, expiresAt}`): removal by content (case-insensitive), **entries whose `expiresAt` is `PERMANENT` can never be removed by the model**; adding an existing content *replaces* it (so the model can refresh an expiry instead of duplicating).
- **String lists** (`GoalsForNextYear`, `Relationships`, `RecentImportantEvents`): same remove-then-add, case-insensitive, no duplicates. Events only touched when the model returned something.
- **Scalars**: `Profession`, `LastInteractionWithPlayer`, `LatentMoodForNextInteractionWithPlayer` overwritten only when non-blank; `Arousal` only when within 0..100.
- Every checked instance: `IsDirty = true`, checkpoint advanced, even when the model reported no change (prevents re-analysing the same window).
- Persisted with one `UpdateCharacterSheetsInstanceAsync` for the whole chat; failure re-queues.
- No time-based expiry job exists: `expiresAt` is prose ("PERMANENT", "SEMI-PERMANENT", durations) that the *model* is expected to evaluate against `{{current_story_datetime}}` on later cycles.

## How the state is used afterwards
Instances are what character-oriented prompt builders read (see `PromptContext/Builders/Pathfinder` and the character/directive builders) and what the UI sheet-instance editor shows (`CharacterSheetInstance` endpoints in `Core.WebApi/Controllers/CharactersController`). I did not trace every builder that reads these fields; check `grep CharacterSheetInstance` in `PromptContext` before assuming where a field is consumed. In the backend, only this processor sets `IsDirty`; whether the UI's instance editor sends it back is not verified.

## Rough edges (documented, not fixed)
- The checkpoint advances even if the model returned malformed-but-parsable JSON with no updates, so that window of events is skipped permanently.
- Swipe/delete of messages before the stability window cleared can still occur in the excluded tail only; edits of older messages are not reflected (state already applied).
- `FindInstanceByName` can match the wrong person when two characters share a first name (first match wins).
- If `response` fails to deserialize it is null and the cycle still completes with checkpoints advanced.

## Editing guide
- New mutable field: sheet DTO (Storage), the builder snapshot (`CharacterCurrentStatus`), the response DTO, the diff application block here, the preset/schema and the frontend sheet type. Keep the *snapshot* in the builder in sync: fields not in the snapshot cannot be updated sensibly.
- Make thresholds configurable: move the two constants into `GlobalSettings` and read them in both `SceneTrackerPostProcess` and the builder (they must stay the same value in both places).
