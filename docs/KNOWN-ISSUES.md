# Known issues (collected from the CLAUDE.md files)

Bugs and design gaps found while documenting the code. **None are fixed by the documentation work.** Each entry points to the doc holding the context. Before fixing, re-verify against current code (line numbers/behaviour may have moved); when fixed, delete the entry here *and* the note in the owning doc.

Priority: **P1** wrong behaviour users can hit, **P2** data-integrity risk / latent bug, **P3** cleanup.

## P1 - wrong behaviour
| Area | Issue | Doc |
|---|---|---|
| SceneTracker | `ForceRefreshSceneTrackerWorkflow` queues a `main` query instead of `sceneTracker` (the "refresh tracker" action regenerates the reply). Most important one. | `Core/LLMProviderProcessors/SceneTracker` |
| Builders | `SkillChecksResultsBuilder` writes `</skills_definition>` where the opening tag belongs (malformed prompt section). | `Core/PromptContext/Builders` |
| Builders | `RelevantComputedSummariesOnlyBuilder` returns short-term summary ids. | `Core/PromptContext/Builders` |
| Summary | Relevant-summaries processor fills the "very long" slot from `LongTermSummaries`. | `Core/LLMProviderProcessors/Summary` |
| DynamicCharacter | Interactive query stays `WaitingOnBackgroundTask` forever if any earlier step of the saga fails. | `Core/LLMProviderProcessors/DynamicCharacterCreator` |
| DynamicCharacter | Sheet processor tests the wrong variable after `UpdateCharacterSheetsInstanceAsync`. | `.../DynamicCharacterSheetCreator` |

## P2 - integrity / latent
| Area | Issue | Doc |
|---|---|---|
| Messages | `CreateOrUpdateMessageAsync` null-checks `hotMessages` instead of `chat`; first-message branch skips chat activity bump and cold handling. | `Storage/DataAccessLayer/Messages` |
| Messages | Id lookup/delete only search hot; messages moved to cold are "not found"; ids stored elsewhere (`LinkMessageId`, `MessageIdTracker`) can dangle. | same |
| Messages | `NbColdMessages` loses meaning once cold trimming starts; cold move is fire-and-forget and races the next write. | same |
| Storage (all) | Whole-row JSON rewrites -> last-writer-wins races (messages, summaries, instances, rolls, tracker). Mitigated only by dependency tags. | `Storage/DataAccessLayer` |
| Summary | Merge is add-then-delete (non-atomic); short summary stored before messages flagged `Summarized`; `FlushComputedSummaryAsync` doesn't persist; evaluation race. | `Core/LLMProviderProcessors/Summary`, `Storage/.../Summary` |
| SceneTracker | Delete-message rollback mostly a no-op, no null check; `UpdateSceneTracker` wipes `LinkMessageId`; PostProcess callers ignore its return; refined tracker is not re-validated. | `Core/LLMProviderProcessors/SceneTracker` |
| Worker | `GetTagsFromIdleProvidersAsync` is a debug stub; the lock is just a status update, so a single worker is assumed. | `Core/BackgroundServices` |
| DynamicCharacter | Ungrouped `&&`/`||` in placeholder-instance removal; orphan `Character` created without rollback. | `.../DynamicCharacterCreator`, `.../DynamicCharacterSheetCreator` |
| CharactersMutations | Checkpoint advances even when the model returns no/invalid updates; `FindInstanceByName` first-match ambiguity. | `Core/LLMProviderProcessors/Pathfinder/CharactersMutations` |
| Pathfinder DAL | `UpdateCharacterSheetsInstanceAsync` replaces the whole list and swallows exceptions without logging. | `Storage/DataAccessLayer/Pathfinder` |
| Cohesion | `CharactersAdherenceEnforcement` duplicates `CharactersCohesionEnforcement` and shares its storage row; stale `ProseCohesion` rows persist. | `Core/LLMProviderProcessors/Cohesion` |

## P3 - cleanup / misleading
| Area | Issue | Doc |
|---|---|---|
| Builders | Non-overflow merge skips `InjectMacros`; `{{char}}` always resolves to the first character. | `Core/PromptContext/Builders` |
| Cohesion | Prose/style chain mostly dormant (only proseValidator + proseGuardian queued) while queuer comments suggest otherwise; editors duplicate weaker mutation guards vs `ProseMutationApplier`; ProseValidator reuses a log GUID (`619646fc-...`) from the scene tracker validator. | `Core/LLMProviderProcessors/Cohesion` |
| Summary | No reader found for overflow tier; `SummaryConfig.cs` looks legacy. | `Core/LLMProviderProcessors/Summary` |
| CharactersMutations | Thresholds hard-coded. | `.../CharactersMutations` |
| WebApi | Duplicate DI registration of `IGetBackgroundQueriesByChatIdWorkflow`; namespace oddities. | `Core.WebApi` |
| ChatAdditions | Low-entropy `Random(DateTime.UtcNow.Millisecond)`; raw model output stored uncleaned. | `Core/LLMProviderProcessors/ChatAdditions` |
| Platform | No auth, CORS wide open, HTTP 200 even for logical failures (status is `code` in the body). By design today, but a risk if exposed beyond localhost. | `Core.WebApi` |
