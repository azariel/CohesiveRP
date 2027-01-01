# Services/LLMApiProvider

The **wire-format layer**: turns the provider-agnostic `IPromptContext` into the JSON body a specific kind of LLM API expects, and turns the raw HTTP response back into the neutral `IHttpLLMApiQueryResponseDto`. `HttpLLMApiProviderService` (one level up, see `../CLAUDE.md`) owns *when/where/how often* a call is made (provider selection, fallback, error balance, streaming). This folder owns only *what the bytes look like*.

## Business role
Users configure providers (`LLMProviderConfig`: URL, model, `Stream`, sampling settings, error behaviour, `LLMProviderType`). Everything upstream (builders, processors) is provider-blind. A provider type is the only switch point:
- Outgoing: `LLMApiQueryPayloadBuilderFactory` maps `LLMProviderType` to an `ILLMApiQueryPayloadBuilder`.
- Incoming: `Utils/LLMApiQueryResponseDtoConverter.Convert(type, raw)` maps the same enum to a DTO type.
`OpenAICustom` (OpenAI-compatible chat/completions: llama.cpp, vLLM, OpenRouter-like servers) and `KoboldCpp` (same wire format, plus banned strings) exist. Any other value logs a unique GUID and returns null.

## Request side (OpenAI)
- `OpenAILLMApiQueryPayloadBuilder.BuildPayload(promptContext, providerConfig)`:
  - Messages: copied from `promptContext.Messages` (normally a single `system` message, see `PromptContext/Builders`).
  - `max_tokens`: `promptContext.MaxTokensToGenerate ?? 2048`. The preset's Format sets it, so per-step budgets live in presets, not here.
  - Sampling: copied from `providerConfig.SamplingSettings` (temperature, min_p, DRY x4, XTC x2, top_p, top_k, Adaptive-P x2 as `adaptive_target`/`adaptive_decay`, omitted when null). These are llama.cpp-style extensions, ignored by strict OpenAI. Presence/frequency penalty and stop sequences are **commented out** and not sent; enabling them requires also exposing them in the UI settings.
  - `stream`: from the provider config, not the prompt.
- **Structured output**: if `promptContext.JsonSchemaDocument` is set, `response_format = {type: json_schema, json_schema: {name, strict: true, schema}}`. This is the mechanism behind every "LLM must answer in this JSON" step (SceneTracker, skill checks, character creation...). The schema is produced by `StrictJsonSchemaGenerator` / `[JsonSchemaRequired]` or stored in the preset. Strict mode means servers reject/trim anything outside the schema, so a schema change must be paired with the parser/DTO the processor deserializes into.
- `TryGetPayloadAsSimpleString`: inverse helper used for logs/UI, returns the raw string if anything fails. It is lossy by design.

## KoboldCpp banned strings (anti-slop)
`KoboldCppLLMApiQueryPayloadBuilder` adds `banned_strings` to the OpenAI payload. KoboldCpp ignores case, and rewinds then regenerates when a phrase appears.
- Source: `FileBannedStringsProvider` reads `banned_strings.txt` (backend working directory) on every call. One quoted JSON string per line; a trailing comma is allowed. A missing file sends nothing. Invalid or blank entries are logged and skipped.
- Scope: `Main` preset only, and never with a JSON schema, because the rewind doesn't restore the grammar state.
- The builder adds straight and curly apostrophe variants and caps the list at 768 (KoboldCpp limit).
- KoboldCpp bans **every token containing** an entry that is a single token shorter than 12 characters.

## Response side
- `OpenAIChatCompletionResponseDto` implements `IHttpLLMApiQueryResponseDto`; `DirectMessagesResponseDto` is a thinner variant (`choices` as messages + `code`). Both expose `IPromptMessage[] Messages` so callers never see provider shapes.
- `LLMApiResponseMessage` is a generic `IPromptMessage` (role as string enum + content) for deserialization.
- Usage DTOs (`OpenAIUsage`, `PromptTokensDetails`, `CompletionTokensDetails`) exist for token accounting; they are optional on many local servers, so never assume non-null.
- Deserialization uses the lenient `JsonCommonSerializer` (unknown fields ignored). A failure is logged and returns null; the caller treats null as a failed call and the error-balance logic in the service applies (`../ErrorHandlers/LLMApiProviderErrorState`: errors balance + timeout-until, per provider config).
- Streaming does **not** go through this converter: `HttpLLMApiProviderService` parses SSE `data:` chunks itself (`delta.content` and `delta.reasoning_content`) and assembles the final text. Keep that in mind when adding fields: a field added to the non-stream DTO needs separate stream handling.

## Adding a new provider type
1. Add an `LLMProviderType` value (Storage, plus frontend provider form if user-selectable).
2. New folder `LLMApiProvider/<Name>/` with a payload builder implementing `ILLMApiQueryPayloadBuilder` and request/response DTOs; the response DTO must implement `IHttpLLMApiQueryResponseDto`.
3. Add the case to `LLMApiQueryPayloadBuilderFactory` **and** to `LLMApiQueryResponseDtoConverter`. Forgetting the converter compiles and fails at runtime with a logged GUID.
4. Check `HttpLLMApiProviderService` streaming parsing, which is OpenAI-shaped.
5. Decide how `JsonSchemaDocument` maps (some APIs use tool/grammar constraints instead of `response_format`); if unsupported, the processors' parsers must tolerate prose around JSON.

## Gotchas
- Two sources of truth for sampling: provider config (sent) vs presets (only `MaxTokens` and the schema travel). Per-step temperature is not supported today.
- Nullable is disabled; `JsonIgnore(WhenWritingNull)` is applied only to `response_format`, `banned_strings` and the Adaptive-P fields. Other null fields are serialized as null and some servers reject that.
- Prompt/response logging is done by the service into `logs/prompts`; do not log payloads here.
