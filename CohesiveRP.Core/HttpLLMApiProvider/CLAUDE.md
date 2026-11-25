# CohesiveRP.Core/HttpLLMApiProvider

Currently holds a single file, but an important one: `IHttpLLMApiQueryResponseDto`, the **provider-agnostic contract of an LLM answer**.

```csharp
public interface IHttpLLMApiQueryResponseDto : IWebApiResponseDto
{
    IPromptMessage[] Messages { get; }   // serialised as "messages"
}
```

Whatever inference server answered (OpenAI-compatible, KoboldCPP, ...), the rest of Core only sees "an HTTP result code + an array of messages". That is what `HttpLLMApiProviderService.QueryApiAsync` returns, what `LLMQueryProcessor.ProcessQueryAsync` serialises into `BackgroundQuery.Content`, and what every processor later deserialises as `LLMApiResponseMessage[]`.

## Where the real implementation lives
The folder name is historical: the provider logic is under `../Services/`:
- `Services/HttpLLMApiProviderService` - provider choice (priority, concurrency, errors, fallbacks), HTTP/streaming call, prompt logging.
- `Services/LLMApiProvider/*` - payload builders per `LLMProviderType`, response DTOs, converter. See `../Services/CLAUDE.md` for the full explanation.
- Implementations of this interface: `Services/LLMApiProvider/OpenAI/BusinessObjects/Response/OpenAIChatCompletionResponseDto` (non-streaming OpenAI-style body) and `DirectMessagesResponseDto` (what the streaming path builds after assembling the SSE chunks).

## Rules for this contract
- Keep it minimal. Provider-specific fields (token usage, finish reasons...) stay inside the concrete response DTOs; add them here only if a processor needs them regardless of provider.
- Processors assume the answer to a standard query is a **single message** (several of them check `messages.Length == 1` or take `First()`/`LastOrDefault()`); a provider that returns several choices must be reduced before it reaches this interface.
- It extends `IWebApiResponseDto` (Common) only so that `HttpResultCode` is available; this DTO is not exposed to the frontend.
- Adding a provider type = new `LLMProviderType`, a payload builder, a response DTO implementing this interface, and cases in `LLMApiQueryPayloadBuilderFactory` / `LLMApiQueryResponseDtoConverter`.
