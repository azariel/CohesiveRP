# CohesiveRP.Core.WebApi/Workflows

The **application-service layer** of the Core API. Each HTTP endpoint (`../Controllers/*Controller.cs`) is a thin shell that calls exactly one workflow; the workflow validates the request, orchestrates `IStorageService` and the Core services, and returns an `IWebApiResponseDto` (`...ResponseDtos`). Failures are returned as a `WebApiException` DTO with an `HttpResultCode` (the controller maps it to the HTTP status), unexpected exceptions are caught by `CoreWebApiExceptionMiddleware`.

The frontend (`CohesiveRP.UI.WebFrontend`) calls these routes; the heavy lifting (LLM calls) is **never done inside a request**. Workflows enqueue `BackgroundQuery` rows (see `CohesiveRP.Core/LLMProviderProcessors`) and return immediately; the UI follows progress through the BackgroundQueries and InteractiveUserInputQueries endpoints.

## Conventions
- One class per use-case, `IXxxWorkflow` interface in `Abstractions/` next to it, registered as **singleton** in `../CustomServices.cs` (a new workflow must be registered there, with its controller route and request/response DTOs).
- Workflows are stateless: dependencies are `IStorageService`, `ISummaryService`, `ILLMProviderProcessorQueuer`, converters. No DAL access, no `HttpContext`.
- Responses never expose storage models directly; they map to `...ResponseDtos` and replace prompt macros in message text with real names (`ReplacePromptBasicPlaceholders`) so the UI shows names, while storage keeps canonical content.
- Namespaces are inconsistent (`Workflows.Chat` vs `Workflows.Chats`, files named after the wrong class: e.g. `ChatCharacterRolls/GetChatCompletionPresetByIdWorkflow.cs` actually holds `GetChatCharacterRollsWorkflow`). Search by class name.
- Deletions must cascade manually: there are no foreign keys between our JSON-ish tables, so a workflow that deletes an aggregate must delete everything keyed by it (see chat deletion).

## Folders (one per aggregate)

| Folder | Workflows | Notes |
|---|---|---|
| `Messages/` | AddNewMessage, SwipeMessage, DeleteSpecificMessageById, PatchSpecificMessageById, GetSpecificMessageById, GetAllHotMessages, GetPromptByChatId | The turn engine, detailed below. |
| `Chats/` | CreateNewChat, UpdateChat, DeleteSpecificChat, GetSpecificChat, GetAllSelectableChats, GetCharactersByChatId | |
| `Characters/` | GetAll/GetById/Update/Delete, Get/UpdateCharacterLinks (`api/characters/{id}/linkedcharacters`), ImportNewCharacter, ImportCharacterCard, ExportCharacterCard, DeleteCharacterAvatar | Import/export use `Core/CharacterCards` + `DtoConverters`. Only GetAll fills `hasLinkedParent` (computed over all characters). |
| `Characters/CharacterSheets/` | Get/Add/Update/RegenerateCharacterSheet | Blueprint sheet of a character or persona. |
| `Characters/CharacterSheetInstances/` | Get/UpdateCharacterSheetInstance, GetCharacterRelationships, UpdateCharacterRelationship, DeleteCharacterRelationship | The chat-specific living copy. `GetCharacterRelationships` returns one character's `RelationshipMemories` with targets resolved to names, defining moments strongest first. Every relationship carries a `version` (`RelationshipMemoryVersion`: hash of the visible content, not of the aging counters); Update replaces the editable fields of one relationship (lists as a whole, through `CharacterRelationshipEditor`) and answers 409 without saving when the request's `expectedVersion` no longer matches the stored relationship (checked on the fresh read inside the lock, skipped when empty), delete clears one relationship; both run in `MutateCharacterSheetInstancesAsync` and answer with the refreshed list. The sheet update never touches relationship memories. |
| `Personas/`, `Lorebooks/` | CRUD + avatar import; lorebook import | Lorebook import via `Core/Lorebooks`. |
| `ChatCompletionPresets/` | CRUD | The user-editable prompt presets consumed by `Core/PromptContext`. |
| `Settings/` | Get/UpdateGlobalSettings | LLM providers, features toggles, summary thresholds. |
| `SceneTrackers/` | Get, Update (manual edit), ForceRefresh | |
| `ChatCharacterRolls/` | read rolls of a chat | Computes counter-roll display for the UI. |
| `InteractiveUserInputQueries/` | Get by chat, Put | Questions the backend asks the user (e.g. NewCharacterDetected). |
| `BackgroundQueries/` | Get one / by chat | Polling endpoints for LLM progress and streamed content. |
| `IllustrationQueries/` | Get, Add, GeneratePromptInjectionForMainCharacterAvatar | Entry to the ComfyUI pipeline. |
| `*.json` (root of this folder) | `CohesiveRP-MainAvatarGenerator-v1.1.json`, `CohesiveRP-AvatarVariantsGenerator-v1.1.json` | ComfyUI API-format workflows (despite the folder name, these are *ComfyUI graphs*, not C# workflows). Node ids are hard-coded in `Core/ComfyUI`; see its CLAUDE.md before editing. |

## The message turn (`Messages/`)
- **AddNewMessage**: refuses (400) while a `main` query for that chat is pending/running (one reply at a time); "aseptises" the greeting messages (replaces `{{char}}`/`{{user}}` placeholders stored in a fresh chat once the real persona is known; only before the first user message and < 20 messages); if `QueueDependentBackgroundTasks`, calls the queuer for the *before* and *during* stages; stores the user message with macros resolved to the display names (from character sheet instances when available); queues the `main` query with the dependency list that makes it wait for the scene tracker, skill checks, narrative direction etc. and for the previous turn's prose guardian; touches `LastActivityAtUtc` of the chat's characters (UI ordering); fire-and-forgets summary evaluation. Returns the user message + `MainQueryId`. An empty message content is allowed (continue/regenerate-style turns): only the main query is queued.
- **SwipeMessage**: regenerate the last AI reply: deletes it, **gives back** one freeze/injection turn to every skill-check roll (so the same rolls are injected again, keeping alternatives comparable), queues `main` again. It does *not* re-queue the before-main analysis steps.
- **DeleteSpecificMessage**: deletes, then invalidates derived state: all rolls are cleared and the scene tracker reverts to `PreviousContent`. (TODO in code: interactive inputs).
- **PatchSpecificMessage**: user edits of a message's content.
- **GetPromptByChatId**: builds the real prompt of a tag via `PromptContextBuilder` and renders it as text for the UI debug/preview, without calling any LLM.

## Other flows worth knowing
- **CreateNewChat**: requires a default persona; the chat starts with the main character, its linked characters and theirs (`CharacterLinksUtils.ExpandLinkedCharacterIds`, main first); pre-links the lorebooks inherent to all of them; copies the character avatar as the chat avatar; inserts the character's first message(s).
- **UpdateChat**: validates that characters/lorebooks exist, at least one character, handles persona switch (rewrites the stored messages' persona name placeholders).
- **DeleteSpecificChat**: cascades through background queries, interactive inputs, illustration queries, scene tracker, summaries, hot+cold messages, lorebook instances, sheet instances, the chat row, then on-disk chat files. When you add a new per-chat table (e.g. a new chat-addition artifact), add it here too, otherwise rows leak.
- **ImportNewCharacter / ImportCharacterCard / ExportCharacterCard**: card <-> `Character` + `CharacterSheet` + embedded lorebook; creates the avatar asset tree.
- **RegenerateCharacterSheet / GeneratePromptInjectionForMainCharacterAvatar**: unlike everything else these call the LLM **synchronously** through the provider service with a dedicated preset (`SPECIAL_CharacterSheetGeneration`, `IllustrationPromptInjectionForCharacterAvatar`) because the user clicked a button and waits; the earlier background-query based version is left commented out.
- **PutInteractiveUserInputQuery**: records the user's answer (`UserChoice`, status). Setting the status back to `Pending` is what lets `DynamicCharactersCreatorWorker` start character creation.
- **ForceRefreshSceneTracker**: currently queues a background query tagged `main` with a `sceneTracker` dependency (marked TODO in code, likely not what is intended); check before relying on it.
- **GetChatCharacterRolls**: reads rolls and the character sheet instances to present both rolls and counter-rolls; characters without a sheet get a synthetic "perfectly average" sheet for display.

## Editing guide
- New endpoint: DTOs in `RequestDtos`/`ResponseDtos`, interface in `Abstractions/`, workflow, singleton registration, controller action, frontend service call.
- Keep workflows free of LLM/prompt logic. If a use-case needs the LLM, enqueue a background query (preferred) or call the provider service with an existing preset type.
- Anything derived from messages (rolls, scene tracker, summaries `Summarized` flags, lorebook sticky state) must be reconciled when messages are swiped, edited or deleted. Check each when adding derived state.
- Please suggest updates to this file when workflows or the turn orchestration change.
