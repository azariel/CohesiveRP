# CohesiveRP.Core/ComfyUI

Integration with [ComfyUI](https://github.com/comfyanonymous/ComfyUI) (a node-graph image generation server) used to produce character avatars: a set of **source portraits** per outfit and then **expression variants** that keep the same face. Optional feature (`GlobalSettings.FeaturesSettings.EnableComfyUI`); the only caller is `BackgroundServices/Characters/IllustratorMainAvatarsQueriesWorker`.

## Business purpose
Chats show a character avatar that reacts to the scene (facial expression, outfit/state of dress). Instead of requiring the user to draw all of those, the backend generates:
1. *Main/source avatars* from the character's illustrator prompt: `MainAvatarWorkflowInjector` + `Workflows/CohesiveRP-MainAvatarGenerator-v1.1.json`.
2. *Expression avatars* from a source avatar, identity-locked through IPAdapter: `ExpressionWorkflowInjector` + `Workflows/CohesiveRP-AvatarVariantsGenerator-v1.1.json`.
Files then land in the frontend `public/characters/<name>/...` tree (see `../Utils/CLAUDE.md`), and `MainLLMQueryProcessor` picks the right one per message.

## Pieces
- `Client/ComfyUiClient` (+ `IComfyUiClient`, `ComfyUiEndpointConfig` from `Common/Configuration`): protocol wrapper.
  - `ConnectAsync` opens `ws(s)://<base>/ws?clientId=<guid>` (a `ClientWebSocket` is single-use, so a stale one is recreated).
  - `SubmitAsync(apiWorkflowJson)` -> `POST /prompt` -> `prompt_id`.
  - `WaitAsync(promptId, saveImageNodeId)` reads websocket messages until `execution_complete` (or `executing` with node `null`) for that prompt, throws on `execution_error`, then `GET /history/<id>` and returns the first image of the given SaveImage node.
  - `DownloadAsync` -> `GET /view`; `UploadImageAsync` -> `POST /upload/image` (type `input`, overwrite) so a `LoadImage` node can reference a source avatar; `IsAvailableAsync` -> `GET /system_stats`.
  - One shared websocket per client instance: calls must be sequential. The worker is single-threaded for that reason. Registered as a singleton with a default `ComfyUiEndpointConfig` (`CustomServices.cs`).
- `AvatarGenerationRequest`: the neutral input of both injectors (prompts, seed, size, source file, expression). `Seed` is mandatory (injectors throw if null) because seeds are the identity key between source and expression images.
- `*WorkflowInjector`: loads an **API-format** workflow JSON (ComfyUI "Save (API format)") and overwrites specific node inputs by **hard-coded node id**. 

## Node id contract (breaks silently if the JSON is re-exported with new ids)
`SetInput` throws `InvalidOperationException` if a node id/`inputs` block is missing, so a mismatch fails loudly at generation time, but only then.

| Injector | Node ids |
|---|---|
| Main avatar | checkpoint `6`, clip layer `3`, positive text `34`, negative text `9`, master seed `64`, SEGS detailer seed `40`, latent size `7`, filename prefix `63`, **SaveImage `54`** |
| Expression | source image `2`, checkpoint `6`, clip layer `10`, positive text `51`, negative `267` (`string_a`), master seed `29`, face detailer seed `17`, latent size `21`, filename prefix `297`, **SaveImage `23`** |

If you edit a workflow in ComfyUI: re-export in API format into `CohesiveRP.Core.WebApi/Workflows/`, bump the version in the filename, update `CoreConstants.WORKFLOW_GENERATE_*` and the node tables above/in the injector. The path in `CoreConstants` is relative to the working directory of the running WebApi (the files are read at generation time with `File.ReadAllTextAsync`, so they must be copied to the output folder).

Checkpoint name / clip-skip injection is currently commented out: the model is whatever the workflow JSON contains (a planned "checkpoint profile" setting).

## Editing guide
- Image content rules (prompt tags, age-group tags, resolution) are in the worker, not here; this folder is transport + templating only.
- Keep the client free of storage/business concepts so another image provider could be plugged behind a similar interface.
- Please suggest updates to this file when workflows or node ids change.
