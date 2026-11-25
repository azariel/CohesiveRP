# Turn lifecycle: what happens between "user presses send" and "next turn is ready"

This is the cross-module story of one roleplay turn. Each stage links to the CLAUDE.md that owns the detail. Read this when a change touches *ordering* (what must finish before what), because ordering is encoded in data (`Priority` + `DependenciesTags` on background queries), not in code flow.

## Core idea
A turn is not one LLM call. It is a small graph of background queries scheduled per chat:
```
        ┌────────── BEFORE main (user is waiting, Priority Highest, usually no deps) ──────────┐
user ─▶ │ sceneTracker   skillChecksInitiator   narrativeDirection   relevantSummaries        │
msg     │                        └────────────── reflection (optional, waits for the above) ──┘
        ▼
       main  (waits for all "before" tags + the previous turn's proseGuardian)
        ▼
        AFTER main (queued by main's own processor):
        proseValidator ─▶ proseEdition ─▶ styleValidator ─▶ styleEdition ─▶ proseGuardian (High, blocks the NEXT main only)
        (charactersAdherenceEnforcement exists but is currently commented out of the queuer)
        ▼
        AFTER post: narrativeArchitecture (VeryLow, background plotting, only past ~50 messages)
```
Summaries (`shortSummary`... `overflowSummary`) run on the side at low priority, queued by `SummaryService`, never blocking the reply.

## Stage by stage
1. **HTTP: `AddNewMessageWorkflow`** (`Core.WebApi/Workflows/Messages`, see its CLAUDE.md).
   - Rejects with 400 if a `main` query for that chat is pending/running (one reply at a time per chat).
   - First user message: "asepticises" the greeting/previous messages.
   - If `QueueDependentBackgroundTasks`: calls the BEFORE and DURING queuers (`LLMProviderProcessors/Queue/*`).
   - Stores the user message, creates the `main` query (Highest, dependencies listed below), bumps character `LastActivity`, fires `SummaryService.EvaluateSummaryAsync` (fire-and-forget), returns `MainQueryId`.
2. **BEFORE queuers** (`Queue/BeforeMainGeneration`): sceneTracker only after >4 messages (a tracker on a near-empty chat hallucinates); narrativeDirection after >5 messages and again when its `RefreshCooldown <= 0`; skillChecksInitiator and relevantSummaries always. `reflection` is gated off by default.
3. **DURING queuer**: `skillChecksDescriptor` (High), only when the chat has rolls involving the persona; depends on `skillChecksInitiator`.
4. **Scheduling**: `BackgroundQueriesWorker` (see `CohesiveRP.Storage/DataAccessLayer/BackgroundQueries/CLAUDE.md`) polls each second. `main` carries dependencies on every "before" tag plus `proseGuardian` (the previous turn's post step), so it is physically blocked until they leave the queue. A dependency that ends in `Error` stops counting as active (the scheduler only looks at Pending/InProgress/final-instruction rows; the Error row itself is purged at next startup), which unblocks main: a broken tracker degrades the turn but does not freeze the chat.
5. **Main processor** (`LLMProviderProcessors/Main`): builds the prompt (`PromptContext/Builders`), calls the provider (`Services` + `Services/LLMApiProvider`), then in `ProcessCompletedQueryAsync`:
   - Parses the reply, stores the AI message (`Summarized=false`, roleplay datetime unknown yet, it comes from the scene tracker).
   - Advances lorebook sticky/cooldown state.
   - Calls the AFTER-main queuer **before** marking itself Completed, so main is still in the queue and gates every post step through their `main` dependency.
   - Pre-resolves the avatars to show (from the scene tracker), flushes then re-evaluates summaries.
   - Per-turn counters, decremented exactly once per delivered reply: narrativeDirection `RefreshCooldown` and `InjectInMainPrompt=false`, narrativeArchitecture `RefreshCooldown`, skill-check `NbRemainingRollFreeze` / `NbRemainingInjectionTurns`.
6. **AFTER-main chain** (`Queue/AfterMainGeneration`): each step lists all earlier steps as dependencies, so the chain is strictly serial even though all rows are created at once. Validators/editors may rewrite the visible AI message (see `LLMProviderProcessors/Cohesion`). `proseGuardian` is the exception: High (not Highest) priority, and it blocks the *next* `main`, not the current display.
7. **AFTER-post** (`Queue/AfterPostGeneration`, queued by proseGuardian's processor): narrativeArchitecture at VeryLow priority, depends on main/skill checks/tracker/reflection, so it only runs in idle time.
8. **Frontend** (`CohesiveRP.UI.WebFrontend/src/main/components/modules/chat`): `mainQueryId` is stored in the `activeModule` context; the chat polls background queries for the chat id, shows a temporary AI message (and streamed text) until the tracked query disappears, then refreshes messages. Post steps keep running after the reply is visible, which is why the UI may show a message that is edited moments later.

## Swipe / regenerate (`SwipeMessageWorkflow`)
Deletes the last AI message, **rolls the skill-check counters back** (+1 on freeze and injection turns, mirroring step 5), and queues a new `main` with the same dependency list. It does **not** re-queue the BEFORE tasks: the swipe reuses the existing tracker, directions and rolls. Consequently anything main decrements must be restorable by swipe (this is the invariant to preserve). Narrative direction/architecture cooldowns are *not* restored by swipe today, so a swipe consumes one turn of cooldown.

## Invariants to protect when editing
- One `main` per chat at a time (enforced in the workflows, not the DB).
- Ordering lives in `DependenciesTags`. A new step must declare what it waits for, and any step that must run before `main` must be added to **both** main-creating workflows (add and swipe).
- Main-side counters are decremented only after the AI message is stored; swipe must undo each of them.
- Dependencies match tags within the same chat only; a cycle silently deadlocks that chat.
- `DynamicCharacterCreator` depends on *every* tag, so it waits for an idle chat.
- Crash safety: on restart `InProgress` becomes `Pending` (content dropped) and half-applied final instructions are replayed, so processors' apply phases must be idempotent.
- Everything LLM-shaped fails soft: a null prompt, null parse or provider outage re-queues or errors the single query; it must not throw out of the worker loop.

## Where to look
| Question | File |
|---|---|
| Add a step to the graph | `docs/ADDING-A-PIPELINE-STEP.md` |
| Why is main waiting? | worker rules in `CohesiveRP.Storage/DataAccessLayer/BackgroundQueries/CLAUDE.md` |
| What is in the prompt? | `CohesiveRP.Core/PromptContext/CLAUDE.md` and `Builders/CLAUDE.md` |
| Provider choice, fallbacks, streaming | `CohesiveRP.Core/Services/CLAUDE.md` |
| Dice and rolls | `CohesiveRP.Core/LLMProviderProcessors/Pathfinder/SkillChecksInitiator/CLAUDE.md` |
