# Storage / Messages (hot + cold chat history)

The chat transcript. Every feature that reads "what was said" (prompt builders, summaries, scene tracker, cohesion editors, the UI message list) goes through this DAL. Parent: `../CLAUDE.md`. Behaviour built on top of it: `../../../CohesiveRP.Core/LLMProviderProcessors/Summary/CLAUDE.md`, `.../SceneTracker/CLAUDE.md`, `.../Cohesion/CLAUDE.md`, `../../../docs/TURN-LIFECYCLE.md`.

## Business model
- A chat has **one `HotMessages` row** (`ChatId`, `NbColdMessages`, `Messages` as a JSON list) and at most **one `ColdMessages` row** (`ChatId`, `Messages` JSON list).
- **Hot** = the live window: what the UI shows, what prompts read, what the editors mutate. **Cold** = archived overflow, kept only so history is not lost; nothing in the product reads it back today.
- `MessageDbModel` is *not* a table: it lives inside the JSON lists. It carries the text (`Content`, `ThinkingContent`), who spoke (`SourceType`, `CharacterId`, `CharacterAvatars`), in-story time (`InRoleplayDateTime`), real timings for the UI (`StartGenerationDateTimeUtc`, focused start/end, `EndPostGenerationDateTimeUtc` set when `proseGuardian` starts) and **`Summarized`** (the summary pipeline's bookkeeping: true once the message has been folded into a short summary).

## Hot -> cold rule
- Triggered (fire-and-forget, `_ = HandleColdStorageAsync`) after a message is appended **to an existing hot row**.
- When hot count >= `GlobalSettings.Summary.HotMessagesAmountLimit`, the **oldest `limit/5`** messages (by `CreatedAtUtc`) move to cold in one batch (batching avoids doing this every turn). `NbColdMessages` on the hot row is refreshed from the cold row.
- Cold is trimmed (oldest `limit/5` removed) when it reaches `ColdMessagesAmountLimit`: **old history is eventually discarded for good**.
- Consequence for other modules: anything that must see a message must see it while it is hot. Summaries are designed around that: unsummarized messages must not be pushed out before the summary tier consumed them (the hot limit is therefore a setting shared with the Summary feature; see its doc before changing defaults).

## Who writes here
| Writer | What |
|---|---|
| Add-message / swipe / regenerate workflows (`Core.WebApi/Workflows`) | create user messages and placeholder assistant messages |
| `Main` processor + PostProcess | fill the assistant message content, timings, avatars |
| Summary processors | flip `Summarized` |
| Cohesion editors / `ProseMutationApplier` | rewrite `Content` of the latest assistant message |
| Scene tracker rollback | delete messages (see its doc: rollback is largely a no-op) |
| Chat deletion workflow | `DeleteHotMessageAsync` + `DeleteColdMessageAsync` (both must run) |

## Invariants / gotchas (read before editing)
1. **`CreateOrUpdateMessageAsync` only creates** (always a fresh GUID); there is no upsert. Edits go through `UpdateHotMessageAsync` / `UpdateHotMessagesAsync`.
2. **Whole-row JSON rewrite -> last-writer-wins.** Two workers updating different messages of the same chat can clobber each other. Cold migration is a detached task and competes with the next write. Keep updates short, re-read right before writing, do not add parallel writers.
3. **Lookup and delete by id are hot-only** (`GetMessageByIdAsync`, `DeleteSpecificMessageAsync` have `TODO: parse Cold`). A message that migrated to cold is "not found". Any feature that references a message id long-term (`LinkMessageId`, `MessageIdTracker` in summaries, scene-tracker links) can dangle after migration; treat "not found" as a normal outcome.
4. **First message of a chat takes a different branch** in `CreateOrUpdateMessageAsync`: the hot row is created and returned immediately, skipping the `Chat.LastActivityAtUtc` bump and cold handling. Harmless at count 1, but do not assume the shared tail always runs.
5. **Null check on the wrong variable**: the "update linked chat" block tests `hotMessages != null` (always true there) instead of `chat != null`; a missing chat row would throw into the catch and the message would not be saved. Fix it when touching this method.
6. **`NbColdMessages` is a counter, not a truth**: once cold trimming starts it no longer equals "messages ever archived". Do not use it to compute message numbers.
7. Fail-soft pattern as everywhere in the DAL: errors are logged with a GUID and the method returns null/false; callers must check.

## Editing guide
- New per-message field: add to `MessageDbModel` (JSON, so no column migration; old rows deserialize with the default) and to `CreateMessageQueryModel`; decide if editors/summaries must preserve it.
- Changing limits or the `/5` batch: re-check Summary thresholds and the UI's "load more" assumptions.
- Making cold readable: implement the TODOs in id lookup/delete first, then audit every id reference listed in invariant 3.
