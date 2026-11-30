# LLMProviderProcessors/Illustrator

The **LLM half** of avatar generation: it writes the text that makes the image model draw a *specific character* consistently. The image half (ComfyUI workflows, queue, files) is `CohesiveRP.Core/ComfyUI/CLAUDE.md` and `IllustratorMainAvatarsQueriesWorker`; the API entry points are `Core.WebApi/Controllers/IllustratorController` (`promptInjection`, `queries`).

## Concepts
- Each `Character` has `ImageGenerationConfiguration.IllustrationMapOutfits[]`: one entry per **outfit state** (`ClothingStateOfDress` enum shared with the scene tracker) with an `IllustratorPromptInjection`, a text fragment injected into the image workflow so the character looks the same in every outfit variant. The scene tracker's `clothingStateOfDress` is what later selects which avatar to show.
- The injection text comes from the LLM, from the character description and sheet, via the `IllustrationPromptInjectionForCharacterAvatar` preset.

## Processor (`MainCharacterAvatar/IllustrationPromptInjectionForCharacterAvatarLLMQueryProcessor`)
Tag `illustrationPromptInjectionForCharacterAvatar` (Lowest priority). Two entry paths:
1. **Dynamic characters**: queued by `DynamicCharacterSheetCreator` with `LinkedId = ShareableNewCharacterLinks`.
2. **User-triggered**: `GeneratePromptInjectionForMainCharacterAvatarWorkflow` calls the same preset *synchronously* through the provider service (see `Core.WebApi/Workflows/CLAUDE.md`); the processor here only serves the queued path.
Behaviour:
- Parses `IllustratorGenerationContents { contents[] { outfit, content } }` (schema generated from the DTO); empty = retry.
- Upserts each outfit into the character's `IllustrationMapOutfits` (matching outfits are overwritten in place, new ones appended) and saves the character.
- Queues an `IllustrationQueryDbModel` of type `CharacterMainAvatarGeneration` for that character: this is the hand-off to the ComfyUI worker, which generates the avatar images per outfit.
- Marks the linked **`InteractiveUserInputQuery` as `Completed`**: this is the end of the "new character detected" saga (`../DynamicCharacterCreator/CLAUDE.md`), so a failure anywhere earlier leaves that question stuck in `WaitingOnBackgroundTask`.
- `LinkedId` unusable = `Error` (not retried).

## Integrity notes
- The prompt injection is character-level and outfit-level; changing the enum `ClothingStateOfDress` requires: tracker schema/instructions, this DTO, the ComfyUI workflow mapping (`Core/ComfyUI`), avatar file naming (`CharacterUtils`), and the frontend avatar selection.
- Avatars are generated asynchronously and long after the character exists; UI must tolerate a character without avatars.
- This step completes the interactive query even if the avatar generation later fails (it has only been *queued*).

## Rough edges (documented, not fixed)
- The processor class is `internal` and its link check returns false without a status when the builder link is missing (the query is then left as-is and the base re-poll decides).
- `UpdateCharacterAsync` failures are not checked before queuing the image generation.
