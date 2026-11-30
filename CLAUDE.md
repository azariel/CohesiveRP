# CohesiveRP (solution root)

A local web application for **roleplay with LLMs** whose main promise is *story coherence over very long sessions*. Instead of one giant prompt, each user message triggers a pipeline of small, specialised LLM calls (scene tracking, dice rolls, narrative direction, the reply, validation, summaries...). Their results are persisted and re-injected into later prompts. Everything runs on the user's machine (SQLite, local/remote OpenAI-compatible inference servers, optional ComfyUI for avatars). Windows 11 is the primary platform.

Read this file first, then the CLAUDE.md of the project you are touching. Each sub-folder doc explains *business rules and cross-module integrity*, not line-by-line code (the code has comments).

## Documentation and Writing Style

You must strictly follow writing style that you will apply to your replies, comments and documentations:
1) Write for a Global Audience: Write in US English, keeping sentences short and straightforward.
2) Choose the Active Voice: Active voice clearly states who or what is performing the action, which improves reading comprehension and text clarity.
3) Keep Documentation Timeless: Avoid time-sensitive words like "now," "new," "currently," or "latest" in product documentation. This prevents content from becoming quickly outdated and minimizes ongoing maintenance overhead.
4) Use Clear and Consistent Terminology: Rely on terminology that can be easily understood by a software engineer. Eliminate ambiguous words and confusing abbreviations.
5) Follow a Clear Hierarchy of Information: Structure extensive technical documents using logical, nested headings to improve scannability. Practice progressive disclosure which implies revealing fundamental concepts first before overwhelming the user with complex details.

## Comments

Keep the comments you create in the code or in markdown files to a strict minimum. When writing comment, you must be concise and to-the-point. You must only explain critical architecture, operations, definitions and interoperability where it is most relevant. Always adapt existing comments (or code) when they don't match the underlying code. Avoid purple prose, we want short and precise comments. Keep your comments and description *AS LEAN AS POSSIBLE*, focusing on the most critical information only.

## Code

Always focus on performance first, code lisibility and maintainability second and standards third. Always make sure to validate the fields, parameters and properties to avoid crashes or unexpected behaviors. Read the code through the lens of a senior programmer. We need to design the changes first, how they should be implemented in the codebase, what kind of architecture is required and the interaction it may have with other concepts and code within the project. Always double-checks yourself and the codebase to avoid introducing complexity where it was unrequired or breaking changes where it should not have. *ALWAYS* follow SOLID principles (Single Responsibility Principle (SRP), Open/Closed Principle (OCP), Liskov Substitution Principle (LSP), Interface Segregation Principle (ISP), Dependency Inversion Principle (DIP)). The code must be self-repairing so that an error don't last forever, it self-heal when possible. Do *NOT* commit the changes, leave the User review all the code first and commit himself. Every changes you make, every features, every fixes MUST be as lean and precise as possible. Avoid changes in many files when you can fix an issue simply by editing few lines. Use basic conditions when ternary ones get overly complex or long.

Code generation speed is *NOT* paramount; code integrity, coherence, performance, maintainability and lisibility is.

### Generalization

Always consider creating utilitary functions where a block of code could be reusable by other classes. Hide complex or specific details by focusing on shared traits. Write logic once in a parent component or function and reuse it across multiple contexts.

### Implementation

When implementing a properly designed plan that was validated by the User, you may use subagents to do the actual implementation. You must validate and review everything that subagents do. You may adapt the plan on the fly to assert for issues, incoherence, performance concerns or SOLID architecture issues. The User is *always* available for any questions you may have. It's primordial to assert proper knowledge of the business logic and the codebase, do *NOT* assume, always verify.

### Avoid

Avoid object property shorthand and anonymous object parameter types when passing objects as function arguments. Pass the value directly as a positional argument when possible. This help with code maintainability.

### Tests suite

Always run the full tests suite at the end of a feature or fix to make sure we don't introduce breaking changes.

## Projects (dependency order)
```
CohesiveRP.Common            shared base: logging, JSON, LLM-output parsers, HTTP/WS clients, shared enums
  -> CohesiveRP.Storage      SQLite + EF Core, one DAL per aggregate, default prompt presets
    -> CohesiveRP.Core       the engine: background-query pipeline, processors, prompt builders, providers, ComfyUI
      -> CohesiveRP.Core.WebApi   HTTP host (controllers, workflows, DI in CustomServices.cs, hosted workers)
         <-HTTP-  CohesiveRP.UI.WebFrontend   React 19 + TypeScript SPA (Vite)
CohesiveRP.Storage.WebApi    unused stub host; ignore
```
| Project | Doc | Start with |
|---|---|---|
| Common | `CohesiveRP.Common/CLAUDE.md` | parsers, logging convention |
| Storage | `CohesiveRP.Storage/CLAUDE.md` -> `DataAccessLayer/CLAUDE.md` -> `.../ChatCompletionPresets/CLAUDE.md` | data model, seeding, presets |
| Core | `CohesiveRP.Core/CLAUDE.md` + one per sub-folder (`LLMProviderProcessors` is the heart; `LLMProviderProcessors/Main` and `Pathfinder/SkillChecksInitiator` go deeper) | the pipeline |
| Core.WebApi | `CohesiveRP.Core.WebApi/Workflows/CLAUDE.md` | endpoints = workflows that enqueue work |
| Frontend | `CohesiveRP.UI.WebFrontend/CLAUDE.md` and `src/**/CLAUDE.md` | modules, polling, shared context |
| Recipes | `docs/ADDING-A-PIPELINE-STEP.md` | the end-to-end checklist for a new LLM step |
| Lifecycle | `docs/TURN-LIFECYCLE.md` | how one turn flows through workflows, queue, processors and UI; ordering invariants |
| Known issues | `docs/KNOWN-ISSUES.md` | every bug/gap found while documenting, by priority, with the owning doc |

## The architecture in one page
1. The UI posts a user message. `AddNewMessageWorkflow` stores it and **enqueues BackgroundQuery rows** (scene tracker, skill checks, narrative direction, relevant summaries... then `main`) with tags, priorities and `DependenciesTags`. It returns immediately with `mainQueryId`.
2. `BackgroundQueriesWorker` (hosted service) schedules pending rows by dependency/priority/provider availability; a processor per tag builds the prompt from a **preset** (`PromptContext` builders), calls the provider (`HttpLLMApiProviderService`, streaming supported), validates the output and stores the result (scene tracker, rolls, a new AI message...).
3. The UI **polls** `api/backgroundQueries` and displays streamed content, then the final message. After `main`, "after" steps run (prose validation/guardian, status update, summaries, narrative architecture, optional character creation + avatars).
4. State is always in SQLite: after a restart the repair logic in the BackgroundQueries DAL resets interrupted work.

## Cross-cutting rules (apply everywhere)
- **Business logic first.** The workflow layer stays thin; LLM logic lives in processors; prompt wording lives in presets (data), never hard-coded in Core.
- **Single door to storage**: only `Core/Services/StorageService` calls DALs. The DB is the source of truth; no process-level caches.
- **LLM output is untrusted**: parse with `LLMResponseParser`, validate, retry via status `Pending`; user-visible prose edits have hard guard rails (sentence ids, dialogue locked).
- **Dependencies are the scheduler**: ordering between steps is only `DependenciesTags` + priority. Missing dependency = race with `main`; too broad = starvation.
- **Enums are persisted/mirrored** (`BackgroundQuerySystemTags`, `ChatCompletionPresetType`, `PromptContextFormatTag`, `MessageSourceType`, clothing/expression enums, Pathfinder enums): append only, never renumber, and grep the frontend for mirrored copies.
- **Derived state must be reconciled** when messages are swiped, edited or deleted (rolls, scene tracker, summaries `Summarized` flags, lorebook sticky state, narrative additions).
- **Per-chat rows must be deleted with the chat** (`DeleteSpecificChatWorkflow`).
- **Logging**: `LoggingManager.LogToFile(<unique GUID>, message, exception)`; every call site has its own freshly generated GUID.
- **No migrations**: `EnsureCreated` only creates missing tables. Defaults are seeded only into empty tables. New columns/new default presets need an explicit plan for existing databases.
- **Settings over constants**: tunables (thresholds, providers, which preset serves which step) belong in GlobalSettings; leave a TODO rather than hard-coding a new one.
- Namespaces often do not match folders; search by class name and do not rename without checking `CustomServices.cs`.
- Prefer small, targeted diffs. Large processors (`MainLLMQueryProcessor`, `SkillChecksInitiator...`, `SettingsComponent`, `ChatCompletionPresetsComponent`, `UserInputComponent`) mix concerns: extract helpers instead of growing them.

## Running it (local development)
- Backend: `CohesiveRP.Core.WebApi` (`https` profile listens on `https://0.0.0.0:7080` and `http://0.0.0.0:7081`; the frontend calls `http://<current host>:7081`, see `src/utils/CLAUDE.md`). Needs: an OpenAI-compatible inference server configured in Settings (default seed points at a developer LAN address), optionally ComfyUI (`ComfyUiEndpointConfig`, default is a LAN IP) with the two workflow JSONs in `Core.WebApi/Workflows`.
- Frontend: `CohesiveRP.UI.WebFrontend` (`npm install`, `npm run dev`; see its `package.json`). The backend writes avatar images straight into the frontend's `public/` folder (`WebConstants.WebAppPublicFolder`), so both projects must sit side by side as in this repo.
- The solution file `Main.slnx` references the frontend folder as `CohesiveRP.UI.WebFrontEnd` (different capitalisation from the folder on disk): mind this on case-sensitive systems.
- Data: SQLite file and logs (`CohesiveRP.log`, `logs/prompts`) are created next to the running backend. Default settings contain developer-specific URLs and a hard-coded dev API token (`GlobalSettingsDal` seed): replace before sharing builds.
- There is no automated test project in the solution. Verify pipeline changes by running a chat and reading the prompt view in the UI (flask icon) and `logs/prompts`.

## Keeping the docs alive
When you change behaviour that a CLAUDE.md describes, update that file in the same change, and tell the user which sections you touched. Suggest new CLAUDE.md files when a folder becomes hard to navigate.
