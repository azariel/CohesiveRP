# LLMProviderProcessors/Main

`MainLLMQueryProcessor` handles the `main` background query: **the roleplay reply the user actually reads**. Everything else in the pipeline exists to make this call better. The LLM call itself is done by the shared `LLMQueryProcessor` base (build prompt from the *Main* preset, call the provider, stream into `BackgroundQuery.Content`); this processor owns what happens **when the reply is complete**. That completion step is where the story state is advanced, so its order and its failure behaviour matter. See `../CLAUDE.md` for the base lifecycle and `../../PromptContext/CLAUDE.md` for how the prompt is composed.

## What "main completed" does, in order (`ProcessCompletedQueryAsync`)
1. **Validate**: base call must succeed; chat must exist; the last message of the answer must be non-empty. An empty answer resets the query to `Pending` and increments `RetryCount` (the user simply waits for a second attempt).
2. **Resolve names** for macro replacement: `{{user}}` = persona full name, `{{char}}` = the chat's **first** character full name, both taken from the chat's `CharacterSheetInstance` first (names may evolve in a chat), see `Core/Utils/CLAUDE.md`.
3. **Store the AI message** (`SourceType.AI`, `CharacterId` = first character, `Summarized=false`): content = `ChatMessageParserUtils.ParseMessage(text with macros injected, removeThinking=true)`, thinking kept separately in `ThinkingContent`, timings (`StartGenerationDateTimeUtc` = query creation = whole-turn time; focused start/end = the actual LLM call). `InRoleplayDateTime` stays null: the scene tracker fills it later. `BackgroundQuery.LinkedId` = the new message id: **this is how the UI finds the final message**.
4. **Lorebook sticky/cooldown bookkeeping** (only if the prompt used `LoreByKeywords`): take the entries the builder flagged as newly triggered through the `TrackedLoreEntitesShareableContext` link; create missing `LorebookInstance` rows for the chat; decrement every tracked entry's sticky/cooldown counter by one (once per AI reply) and remove those that reached 0/0; add the newly triggered ones (deduplicated per message+entry). Semantics: `Core/Lorebooks/CLAUDE.md`.
5. **Queue the "after main" steps**: `ILLMProviderProcessorQueuer.QueueProcessorsOnAfterMainGeneration(chat)` (prose validation/guardian, status update, summaries, narrative architecture...). Done *before* avatars/summaries so they start as early as possible.
6. **Pick avatars** for the UI from the current scene tracker (see below) and write them on the new AI message; also set the persona avatar on the **last player message**.
7. **Summaries**: flush the computed (relevant) summaries cache and let `SummaryService.EvaluateSummaryAsync` decide whether new summaries are due (it queues them).
8. **Advance injected guidance**: narrative direction is marked "do not inject again" and its refresh cooldown decremented; narrative architecture cooldown decremented; every skill-check roll loses one *freeze* turn and one *injection* turn (the rolls were consumed by this reply). `SwipeMessageWorkflow` gives these turns back to replay identical rolls.
9. Status `Completed`. Any exception after the message was stored sets `Error` with `Content=null` (the message already exists: see "Known gaps").

## Avatar selection (what the UI shows next to the message)
Input: the scene tracker JSON (`VisualSceneTracker`: per character `ClothingStateOfDress`, `FacialExpression`, plus the player's analysis and who the player is looking at). Output: `CharacterAvatarDefinition[]` on the message (`id`, `name`, `outfit`, `expression`, `filePath`).
- Candidates: characters of the chat that have a sheet instance with a first name; order = scene tracker order, but **the character the player is looking at goes first** (the UI shows it as the main avatar; the others become the small grid).
- Per character, the file is chosen from the public asset tree (layout in `Core/Utils/CLAUDE.md`): root `avatar.png` -> outfit folder (fallback `clothed`, else keep root avatar) -> `<outfit>/avatar.png` -> `<outfit>/neutral/avatar.png` -> a **random** image from `<outfit>/<expression>/` when it has files.
- The message keeps the **expression name even when the image fell back to neutral**, so the UI can still reflect the mood.
- Paths are stored relative to the frontend `public` folder and lower-cased (the frontend uses them verbatim: `src/utils/avatarUtils`). Persona avatars resolve the same way under `personas/<id>`.
- TODOs in the code: body position and semen overlays should outrank facial expression. Missing folders/files are normal (no avatar) and must never fail the turn.
- Both lookups are by character name against lower-cased first/last/full name: a character the scene tracker names differently from its sheet gets no avatar.

## How `main` is scheduled (context from the workflows)
`AddNewMessageWorkflow` queues it with dependencies on the "before" steps (scene tracker, skill checks, narrative direction, relevant summaries...) and on the previous turn's prose guardian; the scheduler runs it only when those are finished and an LLM provider serving the *Main* preset type is free. `SwipeMessageWorkflow` re-queues only `main`. The UI follows it by `mainQueryId` and, after completion, may keep the reply provisional while "generation tags" (validators/editors) rewrite it.

## Invariants to protect
- The AI message is created **only here**. Other steps edit it afterwards by id (`LinkedId`); never create a second message for one turn.
- Order in `ProcessCompletedQueryAsync` is deliberate: store message -> lorebook state -> queue after-steps -> avatars -> summaries -> decrement counters. The queued steps read the stored message, and counters must only move once per *completed* reply.
- Counters (`NbRemainingInjectionTurns`, `NbRemainingRollFreeze`, `RefreshCooldown`, lorebook sticky/cooldown) are decremented here and **restored by swipe/delete workflows**; if you add a similar counter, reconcile it in those workflows too.
- The thinking text must never reach `Content` (the UI shows it separately); `ParseMessage` with the removal flag also cleans reasoning that lacks an opening tag.
- Keep file system reads (avatars) tolerant: exceptions in this method turn the whole reply into an `Error`.

## Known gaps (verify before relying)
- The step is not transactional: if it fails after the message was stored (e.g. during avatar IO or summary evaluation) the query ends in `Error` but the message exists, the after-steps may or may not have been queued, and counters may be half-advanced. A retry would add a duplicate message only if the status were reset to `Pending`, which this path does not do.
- Only the first character of the chat is the author (`CharacterId`) even in group chats; multi-character authorship is carried by avatars/prose only.
- Random expression image uses `Random(DateTime.Now.Millisecond)`: simultaneous calls can pick the same image; harmless.
- The class mixes message creation, lorebook state, avatar IO and guidance bookkeeping; if it grows, extract helpers (avatar selection, lorebook tracking) before adding more.

## Editing guide
- New post-reply side effect: add it **after** step 3 and decide its failure behaviour explicitly; prefer queuing a background step over doing work inline.
- New injected-once guidance (like narrative direction): store a flag/cooldown in its chat-addition row, decrement it here, and restore it in `SwipeMessageWorkflow`.
- New avatar rule (body position, overlays): extend the two selection methods keeping the fallback chain; update `Core/Utils/CLAUDE.md` and the asset folder skeleton if new folders are required.

Please suggest updates to this file when the completion logic of `main` changes.
