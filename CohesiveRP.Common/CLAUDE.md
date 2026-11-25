# CohesiveRP.Common

The dependency-free base library of the solution (`net10.0`, `Nullable` disabled, no NuGet packages). Referenced by `CohesiveRP.Storage`, `CohesiveRP.Core` and the WebApi hosts. It holds what must be shared by all layers: logging, JSON handling, the HTTP/WebSocket clients used to reach external services, the contract of web responses/errors, small enums shared between storage and prompts, and the **parsers that make LLM output usable**. It must never reference another CohesiveRP project (that would create a cycle) and holds no business workflow.

```
Common  <--  Storage  <--  Core  <--  Core.WebApi  <--  (React frontend over HTTP)
```

## Business-relevant pieces
### Handling LLM output (the product's robustness lives here)
- `Utils/Parsers/LLMResponseParser`: `ParseOnlyJson` / `ParseOnlyJson<T>` / `ParseOnlyJsonArray<T>` / `ParseFromApiMessageContent<T>`. LLMs wrap JSON in prose or reasoning; these strip `<think>` sections, grab the first balanced `{...}` (nesting up to 3 levels) or `[...]`, then deserialize leniently. Every processor that expects JSON goes through them; on failure they fall back to parsing the raw text (which then throws/returns default) and the processor retries the query. The brace regex only handles three nesting levels: deeper schemas need a smarter extractor.
- `Utils/Parsers/ChatMessageParserUtils`: `ParseMessage` cleans the visible reply (removes thinking tags and leading reasoning, normalises curly quotes, collapses blank lines, `***` -> `**`, comma spacing) and `ParseThinking` extracts reasoning for `ThinkingContent`. Changes here alter every stored AI message.
- `Serialization/JsonCommonSerializer`: the standard (de)serializer: trailing commas allowed, and `TryDeserializeLenient` retries after escaping raw control characters inside strings (LLMs emit literal newlines in JSON strings). Use it instead of raw `JsonSerializer` for LLM payloads.
- `Utils/StrictJsonSchemaGenerator` + `[JsonSchemaRequired]`: generates the strict JSON schema (all `[JsonSchemaRequired]` properties required, `additionalProperties:false`) from a C# DTO. Used when seeding presets so providers can enforce structured answers. The DTOs in `BusinessObjects/` (`FindReplaceResultDto`, `FindReplace`, `ProseValidationResult`, `StyleValidationResult`, `SceneTrackerValidationResult`, `StringResultWrapper`) are such LLM-answer contracts.
- `Utils/SentenceSplitter` + `IdSentence`: splits an AI reply into id-tagged sentences (abbreviation aware), renders them for a prompt, and `Reassemble`s after edits. Sentences containing dialogue quotes are **`IsLocked`**: validators/editors may not alter spoken lines. This is the basis of the safe "surgical prose edit" loop (`FindReplace` actions Delete/Replace/Trim by sentence id).
- `Utils/PromptUtils.ReplacePromptBasicPlaceholders` (`{{char}}`, `{{user}}`) with the placeholder constants. Note `Constants.cs` has namespace **`CohesiveRP.Core`** (not `CohesiveRP.Common`) and also declares case variants that this helper does not replace.
- `Utils/TokensUtils.Count`: placeholder (counts whitespace-separated words, not tokens); summary thresholds and budgets are based on it, so they are approximations.
- `Utils/StringUtils`, `RegexUtils`, `FileUtils.SanitizeNameForWindowsPath` (character names become folder names), `AvatarUtils.GetSeedFromFileName` (parses `_s_<seed>_` from avatar file names, used by Illustration listing).

### Shared vocabulary enums/classes
`MessageSourceType` (User=0, AI=1; persisted and mirrored by the frontend `sourceType`), `KeysEvaluationLogicGate` (lorebooks), `PathfinderAttributes` / `PathfinderSkills` (the dice system vocabulary, mirrored by the frontend sheet form; namespace is `CohesiveRP.Core.LLMProviderProcessors.Pathfinder...` for historical reasons), `AgeGroupAppearance`. Treat them as persisted contracts: never reorder.

### Web contract
`WebApi/IWebApiRequestDto`, `IWebApiResponseDto` (every response exposes `code` = HTTP status as number), `Exceptions/WebApiException` (error body: `code`, `message`; this is what the frontend's `HttpRequestHelper` expects), `ApiException` (thrown by workflows, converted by `WebApiExceptionDtoConverter`), `Workflows/IWorkflow` and `DataAccessLayer/IDal` markers. Changing these shapes breaks the frontend `ServerApiResponseDto`/`ServerApiExceptionResponseDto` mirrors.

### Infrastructure
- `Diagnostics/LoggingManager.LogToFile(<fixed GUID>, message, exception?, verbosity?, path?)`: append-only file log (`CohesiveRP.log`, retries on file locks, never throws), with a verbosity from `CohesiveRPConfig.json` (`Configuration/CommonConfigurationManager`, created on first use next to the executable). **Convention: every call site has its own unique GUID** so a log line identifies its source; generate a new GUID for new lines. The size-based log roll method is currently an empty stub.
- `HttpClient/HttpRestClient`: the only HTTP client for external services (LLM APIs, ComfyUI): bearer auth, GET/POST/PATCH/multipart/bytes, and `PostStreamAsync` that yields SSE lines for streamed completions. `Utils/HttpsCertificateHelper` provides self-signed certificates for the local HTTPS hosts (local inference servers use self-signed certs, so certificate validation is relaxed in the client: check before using against remote hosts).
- `Websocket/WebSocketClient`: mirrors the REST client (send, send-and-receive, stream until `[DONE]`); used by the ComfyUI client to follow generation progress.
- `Configuration/ComfyUiEndpointConfig`: ComfyUI base URL and timeout (defaults are a developer LAN address).
- `OSDependent/`, `ExceptionUtils`, `DateTimeUtils`, `StreamUtils`, `AssemblyUtils`: small helpers. The product targets Windows first (paths with backslashes elsewhere).

## Rules
1. Keep it dependency-free and generic; if something knows about chats, presets or the DB, it belongs in Storage or Core.
2. Changes here have the widest blast radius in the repo: parser tweaks change every LLM step, logging/serializer changes affect all projects. Add behaviour via new methods/overloads rather than modifying existing ones, and verify callers (`grep` across Core and Storage).
3. Do not log secrets or full provider payloads from here (the provider layer logs prompts per provider under `logs/prompts` by design).
4. Public enums are persisted or sent over HTTP: append only.

Please suggest updates to this file when shared contracts, parsers or infrastructure helpers change.
