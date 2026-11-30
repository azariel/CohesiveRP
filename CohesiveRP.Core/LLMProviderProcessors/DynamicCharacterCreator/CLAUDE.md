# DynamicCharacterCreator (+ DynamicCharacterSheetCreator)

Turns a **new character that appears in the story into a real, persistent character** (card, Pathfinder sheet, chat sheet instance, avatar) with the player's consent. Spans: scene tracker -> interactive question in the UI -> background worker -> two LLM steps -> illustration. Sheet-creator folder: `../DynamicCharacterSheetCreator/` (one processor, covered here).

## End-to-end flow
```
SceneTrackerPostProcess            sees a name with no CharacterSheetInstance
   └▶ InteractiveUserInput(NewCharacterDetected, WaitingUserInput, Metadata=name)
UI (InteractiveUserInputComponent)  asks "Create a character for 'the guard'?"  ──▶ PUT interactive query (UserChoice true/false, Status Pending)
Core.WebApi DynamicCharactersCreatorWorker (30 s poll)
   ├─ UserChoice=false ─▶ query Completed (nothing created)
   └─ UserChoice=true  ─▶ queue `dynamicCharacterCreation` (LinkedId = interactive query id), query -> WaitingOnBackgroundTask
dynamicCharacterCreation  (LLM: description + name) ─▶ new Character in storage, added to the chat
   └▶ queue `dynamicCharacterSheetCreation` (LinkedId = {interactiveQueryId, characterId})
dynamicCharacterSheetCreation (LLM: full CharacterSheet) ─▶ blueprint sheet + chat CharacterSheetInstance
   └▶ queue `illustrationPromptInjectionForCharacterAvatar` ─▶ illustration pipeline (see CohesiveRP.Core/ComfyUI/CLAUDE.md)
```
Why consent first: the tracker also reports irregular or temporary figures ("the woman", "the guard"). A character sheet describes one individual, so the human decides which are worth keeping.

## The worker (`Core.WebApi/BackgroundServices/Characters/DynamicCharactersCreator`)
- Picks interactive queries in `Pending`/`Error` (the UI setting `Pending` is the trigger) and only when **the whole chat's background queue is empty** and no non-summary LLM call is running, and an LLM provider tagged `DynamicCharacterCreation` has free concurrency. Character creation must never delay chatting.
- "Lock" = status `Processing` (a reservation, not a DB lock; single worker assumed).
- It does not call the LLM; it only queues the first background query (Lowest priority, dependencies = every tag except the summary tags, itself).

## Processors
- `DynamicCharacterCreatorLLMQueryProcessor` (`dynamicCharacterCreation`): builder `PromptContextCharacterCreationBuilder` provides the story context. Output is parsed as a `Character`; **requires non-empty name and description** (else back to `Pending`). Creates the character (`Creator = "CoherentRp"`, tag `AUTO-GENERATED`, description *not* included in prompts by default, no image config), creates its asset folders (`CharacterUtils.CreateCharacterAssets`), appends it to the chat's `CharacterIds`, then queues the sheet creation (Lowest priority, depends on every tag except its own, so it runs only in a quiet chat).
- `DynamicCharacterSheetCreatorLLMQueryProcessor` (`dynamicCharacterSheetCreation`): builder `PromptContextCharacterSheetCreationBuilder`; output parsed as a `CharacterSheet`. Rejected (retry) when `FirstName` is empty or the placeholder "unknown". `LinkedId` must deserialize to `ShareableNewCharacterLinks` (character id + interactive query id), otherwise `Error` (unfixable). Steps: store the blueprint sheet (`AddCharacterSheetAsync`), remove placeholder *instances* in this chat that had no blueprint and match the new name (the tracker/skill-check step may have created a bare sheet for "the guard" earlier), add a full `CharacterSheetInstance` copy of the sheet for this chat (the living, mutable copy; see `Pathfinder/CharactersMutations`), then queue the avatar prompt injection step (depends on main, cohesion, reflection, summaries, tracker, skill checks); see `../Illustrator/CLAUDE.md` for what happens next.
- Presets: `DynamicCharacterCreatorCompletionPresetInjector`, `DynamicCharacterSheetCreatorCompletionPresetInjector`; JSON schemas come from `StrictJsonSchemaGenerator` over `Character`/`CharacterSheet`.

## Invariants
- Sheet *blueprint* (`CharacterSheet` row, per character) vs *instance* (`CharacterSheetInstance`, per chat) must both exist; mutations only touch instances.
- Name matching between tracker names and sheets goes through `CharacterSheetInstanceHelper.FindCharacterSheetInstanceFromCharacterName` (fuzzy: first/last/full name). Keep new naming logic there.
- Step ordering relies on each step creating the next step's row before completing (same rule as the scene tracker chain).

## Rough edges (documented, not fixed)
1. The interactive query only becomes `Completed` at the very end of the chain, inside `Illustrator/MainCharacterAvatar/IllustrationPromptInjectionForCharacterAvatarLLMQueryProcessor`. Any earlier failure (creator/sheet step in `Error`, or a dropped background query) leaves it in `WaitingOnBackgroundTask` forever, with no retry path from the UI.
2. In the sheet processor, the success check after `UpdateCharacterSheetsInstanceAsync` tests `characterSheetDbModel` (already non-null) instead of the update result, so a failed instance update is not detected, and the avatar step is still queued with the blueprint model.
3. The removal predicate for placeholder instances mixes `&&`/`||` without grouping, so it can match instances that *do* have a blueprint (`||` branches ignore the null check), and it dereferences `CharacterSheet` without null checks.
4. A defaulting rule fills one physical attribute when the model omits it for non-female genders: a content decision hidden in a processor; keep such defaults in the sheet prompt/preset instead.
5. Creator failures leave an orphan `Character` if the sheet step later errors (no rollback).
6. Dependency lists use `Enum.GetValues<BackgroundQuerySystemTags>()`, so adding a tag silently makes these steps wait for it (usually desired; remember when adding long-running tags).

## Editing guide
- Different creation prompt: edit the presets/builders, not the processors. Changing required fields: update the validation in the processor and the schema DTO together.
- Skipping the consent question (auto-create) would mean changing `SceneTrackerPostProcess` to queue `dynamicCharacterCreation` directly; the worker's "only when chat is idle" gate must then be reproduced by dependencies.
