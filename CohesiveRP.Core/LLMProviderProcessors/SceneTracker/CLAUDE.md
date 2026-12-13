# LLMProviderProcessors/SceneTracker

The scene tracker is the app's **structured, per-turn understanding of "what is happening right now"**: roleplay date/time, who is in the scene, and per character facial expression, clothing state, body position, etc. Several features hang on it (in-story timestamps, avatars in the UI, who is "present" for status updates and cohesion, new-character detection, the tracker block injected in later prompts). Overview in `../CLAUDE.md`; this file is the detailed contract. Related: `../../PromptContext/Builders/CLAUDE.md` (the two builders), `docs/TURN-LIFECYCLE.md` (where it sits in a turn).

## Pipeline (3 query tags, 1 shared post-process)
```
sceneTracker ─▶ sceneTrackerValidator ─┬─ no recommendations ─▶ PostProcess
 (draft)         (LLM critique)         └─ recommendations ───▶ sceneTrackerRefiner ─▶ PostProcess
```
- **`SceneTrackerLLMQueryProcessor`** (`sceneTracker`): parses the model output as JSON, checks it deserializes into `VisualSceneTracker`, stores it as the chat's tracker (`CreateOrUpdateSceneTrackerAsync`, with `LinkMessageId` = last message the tracker was built from), then queues the validator.
- **`SceneTrackerValidatorLLMQueryProcessor`** (`sceneTrackerValidator`): strict-schema output `SceneTrackerValidationResult { recommendations: string[] }`. Goal state is *zero* recommendations. If none: runs post-process on the stored tracker. Otherwise stores them as bullet text in `SceneTrackerDbModel.Suggestions` and queues the refiner. Missing tracker in storage = `Error`.
- **`SceneTrackerRefinerLLMQueryProcessor`** (`sceneTrackerRefiner`): regenerates the tracker given the suggestions (instruction builder injects `{{suggestions}}`), overwrites the tracker, clears `Suggestions`, runs post-process. One refinement pass only: the refined tracker is **not** re-validated.
- **`SceneTrackerPostProcess`** (DI service, `ISceneTrackerPostProcess`): the only place where a *validated* tracker causes side effects (below).
- Only the validator uses a JSON schema in the default presets. The draft/refiner presets have none, so their robustness comes from `LLMResponseParser.ParseOnlyJson` plus a deserialization check (lenient serializer: unknown/missing fields pass).

## Storage model (`Storage/DataAccessLayer/SceneTracker`)
One row per chat (`AddSceneTrackerAsync` refuses a second one). Columns: `Content` (JSON), `PreviousContent`, `Suggestions`, `LinkMessageId`. `CreateOrUpdateSceneTrackerAsync` **always shifts** `PreviousContent = old Content` before writing. This shift is load-bearing and subtle, see "PreviousContent semantics".

## Prompt inputs
- `PromptContextSceneTrackerInstrBuilder` (used by tracker, validator and refiner): includes the messages from the latest *user* message to the end (so a group reply with 3 characters is analysed as one unit), fills `{{messages_after_last_scene_tracker}}`, `{{last_scene_tracker}}` (from **`PreviousContent`**, or "Empty. Generate a new scene tracker." if none) and `{{suggestions}}`. Its link value is the last included message id: that is what becomes `LinkMessageId`.
- `PromptContextSceneTrackerBuilder` (validator, refiner, and main-style presets that want it): renders the current `Content` as `<scene_tracker>`.
- Default presets (`ChatCompletionPresets/Injectors/SceneTracker*CompletionPresetInjector`): Directive, World, RelevantCharacters, SceneTrackerInstructions, (SceneTracker for validator/refiner), BehavioralInstructions; 4096 max tokens.

## PreviousContent semantics (read before touching storage or rollback)
`PreviousContent` is not "the tracker from the previous turn" in a stable way:
- Tracker processor save: `Previous = last validated`, `Content = draft`.
- Post-process re-saves the same content, so afterwards `Previous == Content` (both the validated tracker). The refiner path likewise ends with a post-process save.
- Hence at the start of the next turn `{{last_scene_tracker}}` (from `Previous`) equals the last validated tracker. That is why the instruction builder reads `Previous`, not `Content`. Anything that changes the number of saves per turn changes what the model sees as "last tracker".
- `DeleteSpecificMessageByIdWorkflow` tries to roll back one step with `Content = PreviousContent`. Because of the double save, `Previous` usually equals `Content`, so this rollback is effectively a no-op in the normal flow; it only differs mid-pipeline. The `autoUpdatePreviousContent` parameter on `CreateOrUpdateSceneTrackerAsync` is accepted but **unused**, so the rollback save re-shifts `Previous` anyway.

## PostProcess: what a validated tracker triggers
1. Re-save the tracker (see above).
2. Queue `charactersCohesionEnforcement` (Highest, depends only on `skillChecksInitiator`; main waits for it).
3. **Stamp `InRoleplayDateTime`** on the messages of the current turn (from the latest user message to the end) with the tracker's `currentDateTime` if it parses. Message dates therefore arrive *after* the reply is displayed.
4. **New character detection**: any name in `allCharactersActiveInScene` or `charactersAnalysis` without a `CharacterSheetInstance` produces an `InteractiveUserInput` row (`NewCharacterDetected`, `WaitingUserInput`, `Metadata` = name). The user decides; "the guard" must not silently become a sheet. De-dup is a case-insensitive *substring* check against existing queries' metadata (so "Guard" is suppressed once "Guard Captain" exists; and a query with empty metadata suppresses all).
5. **Presence tracking** per `CharacterSheetInstance` (`ConsecutiveMessagesInScene`, `ConsecutiveMessagesAbsentFromScene`, `LastStatusCheckMessageId`, `LastConfirmedAbsentMessageId`) and queueing of `characterStatusUpdate` (Lowest priority, depends on main, cohesion, reflection, relevantSummaries, sceneTracker, skillChecksInitiator). Business rules:
   - In scene: absent counter resets, in-scene counter++. At `CHARACTER_STATUS_UPDATE_MESSAGE_THRESHOLD` (5) cycles, also require at least one *stable* message (older than the last `RECENT_ACTIVITY_STABILITY_WINDOW` = 5 messages, which the status-update prompt ignores because they may still be swiped) since the later of the two checkpoints. Then queue an update for that character and reset the counter.
   - Out of scene after being in: tolerated as flicker (the tracker only lists the most important characters). After `RECENT_ACTIVITY_STABILITY_WINDOW` consecutive absences the exit is confirmed: queue one last update if there is unseen stable content, reset counters, set `LastConfirmedAbsentMessageId`.
   - Never present / steady absence: keep `LastConfirmedAbsentMessageId` fresh so a later return does not drag in a distant history the character was not part of.
   - Independent of the counters above, `UpdatePresence` persists `IsPresentInScene`, `LastSeenInSceneMessageId` and `EnteredSceneAtMessageId`: found in scene while the flag is false = entry (stamped with this cycle's link message id); absent for `PRESENCE_EXIT_MESSAGE_DISTANCE` real messages (constant in `CharacterRelationshipConstants`, TODO settings) = exit. The post-process also runs after the validator and the refiner, so this must stay idempotent per message. The whole loop runs inside one `MutateCharacterSheetInstancesAsync` call.
   - From the same loop, `characterRelationshipUpdate` queries are queued per character (15 stable messages while present, or after the exit while the character has unanalyzed sightings; never twice for a character with one waiting, any number of characters per turn). The window is fixed in the query link when queued, and a character re-entering the scene has its previous stay queued before `EnteredSceneAtMessageId` is overwritten. Details in `Pathfinder/CharactersMutations/CLAUDE.md`.
   - Constants live in `Pathfinder/CharactersMutations/BusinessObjects/CharacterStatusUpdateConstants` (both marked TODO to become settings).

## Why the next-stage rows are created before "Completed"
Each stage inserts the next stage's query *before* marking itself `Completed` (tracker → validator, validator → refiner, post-process → cohesion). `main` is blocked by tags `sceneTracker`, `sceneTrackerValidator`, `sceneTrackerRefiner`, `charactersCohesionEnforcement` in the same chat, so there is never a moment where the chain looks finished and main sneaks in. For the same reason the validator/refiner/cohesion rows deliberately **do not list `sceneTracker`/`sceneTrackerValidator` as dependencies** (commented in code): the creating query is still in the queue at creation time, so such a dependency would deadlock. Keep both properties when adding a stage.

## Other entry points
- `Workflows/SceneTrackers`: `GetSceneTrackerById`, `UpdateSceneTracker` (manual edit from the UI; it saves with null `LinkMessageId`, wiping the link, and shifts `PreviousContent`), `ForceRefreshSceneTracker`.
- Frontend: the chat's user input polls the queue and bumps `sceneTrackerRefreshToken` when a tracker query goes `InProgress`, so the tracker panel refetches (see `CohesiveRP.UI.WebFrontend/src/main/components/modules/CLAUDE.md`).
- Main processor reads the tracker after the reply to choose avatars (`facialExpression`, `clothingStateOfDress`, who the player looks at), see `../Main/CLAUDE.md`.
- Deleting a chat deletes its tracker (`ChatsDal`).

## Known bugs and rough edges (documented, not fixed)
1. **`ForceRefreshSceneTrackerWorkflow` queues a `main` query**, not a `sceneTracker` one (copy-paste: tag and comment). Pressing "force refresh" can therefore trigger an AI reply generation. Intended tag is `BackgroundQuerySystemTags.sceneTracker` (and the other BEFORE steps' ordering must still hold).
2. `DeleteSpecificMessageByIdWorkflow` dereferences the tracker without a null check (chat without tracker yet) and its rollback is mostly a no-op (see above).
3. `UpdateSceneTracker` loses `LinkMessageId`.
4. The refined tracker skips validation by design; a bad refinement is accepted.
5. In `PostProcess`, an invalid JSON sets the *caller's* query `Pending` and returns false, but the callers ignore the return value and still mark themselves `Completed` (so the later status wins and the post-process is lost for that turn).
6. `BusinessObjects` of the Storage tracker folder holds DTOs used across layers (`VisualSceneTracker`, `BasicInformationSceneTracker`, ...). Core's csproj excludes some files from compilation, so check the csproj before assuming a file is built.

## Editing guide
- **Add a field to the tracker**: DTO (`Visual*`), tracker instruction text in the preset, whichever consumer needs it (avatars: `Main`; presence: `PostProcess`), frontend `SceneTracker.ts` type if the UI shows it. Existing databases keep old presets (seeding only fills empty tables), so also tell users to update presets.
- **Add a post-process side effect**: put it in `PostProcess`, never in the three processors, so it happens exactly once per validated tracker, whichever path (validated or refined) got there.
- **Change how often the tracker runs**: the gate (`> 4` hot messages) is in `Queue/BeforeMainGeneration`; swipes reuse the existing tracker (they do not queue BEFORE steps).
