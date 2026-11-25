# src/utils

Cross-cutting helpers. None of them hold state.

## `http/HttpRequestHelper.ts` - the only way to talk to the backend
`get/post/put/deleteFromServerApiAsync<T>` (JSON) and `getBlobFromServerApiAsync` (file download, e.g. character card export). Base URL: `http://<current hostname>:7081/` (so the app works when opened from another device on the LAN). POST accepts `FormData` (avatar/lorebook/card uploads: no JSON header). Every function takes an optional `AbortSignal`.

Contract callers rely on:
- **Never throws**; returns `null` on network failure / abort / unparsable body.
- On HTTP error the *parsed error body* is returned (not null) and typed as `ServerApiExceptionResponseDto` (`code`, `message`). So the canonical success check is `response && response.code == 200 && !(response as ServerApiExceptionResponseDto).message`. Copy it; do not invent another.
- Bodies are parsed by `http/response/HttpResponseUtils.extractFromBody` which also unwraps a top-level array (`[0]`).
- Success responses are `console.log`ged in full (noisy, intentional for debugging).
- Errors are only logged: there is no user notification layer yet (`// TODO: notification to user`).
- Endpoints map 1:1 to `CohesiveRP.Core.WebApi/Controllers` -> `Workflows` (see `CohesiveRP.Core.WebApi/Workflows/CLAUDE.md` for what each does).

## `avatarUtils.tsx` - URL builders for the public asset tree
Images live in this project's `public/` folder, written by the backend (ComfyUI worker, imports). The builders return relative URLs (`./characters/<name lowercased>/avatar.png`, `./personas/<id>/avatar.png`, `./lorebooks/<id>/avatar.png`, `./chats/<chatId>/avatar.png`, `./chats/<chatId>/<avatarId>.png`) or take the `filePath` the backend already put in a message's `CharacterAvatar` (normalised: lower-case, `/` separators). The folder contract is owned by `CohesiveRP.Core/Utils/CLAUDE.md`; change both together. Empty id -> `./assets/empty-avatar.svg`. Callers add `onError` fallbacks (message avatar -> chat avatar -> empty svg). `getAvatarPathFromSourceAvatarDefinition` still has a stray `console.error("FILE: ...")` debug line.

## Formatting
- `DateUtils.ts`: `FormatUtcDate` (message timestamps), `FormatDateTimeToMinutes` (local), `ParseFocusedGenerationDate` (backend dates may lack a timezone and `0001-01-01` means "not set" -> `null`), `FormatDateTimeDurationMinutesAndSeconds` (generation time shown under AI messages: *focused* duration = the main LLM call, total = from the start of the turn's pipeline).
- `fontSizeUtils.tsx`: shrink-to-fit font sizes by name length for chat / character / lorebook tiles.
- `uuid.ts`: `generateUUID` with a fallback for non-secure contexts (LAN HTTP has no `crypto.randomUUID`).
- `HighlightText.tsx` (+ css): the roleplay renderer. `*thought/action*` -> italic cyan, `**strong**` -> bold, `"dialogue"` -> blue (with `*x*` inside quotes bolded); asterisks are stripped from display. Used for message bodies. Only change the regexes with a sample of real LLM output at hand; unbalanced markers must degrade to plain text.

Please suggest updates to this file when the HTTP contract or asset URLs change.
