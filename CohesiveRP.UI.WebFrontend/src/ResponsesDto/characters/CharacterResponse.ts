import type { CharacterAvatar } from "./AvatarPath";
import type { ImageGenerationConfiguration } from "./ImageGenerationConfiguration";

interface CharacterResponse {
    characterId : string,
    name : string,
    creator: string,
    creatorNotes: string,
    description: string,
    conciseDescription: string,
    scenario: string,
    personality: string,
    includeDescriptionInPrompt: boolean,
    tags : string[],
    firstMessage : string,
    alternateGreetings : string[],
    createdAtUtc : string,
    imageGenerationConfiguration: ImageGenerationConfiguration | null,
    sourceAvatars?: CharacterAvatar[] | null;
    // Another character links to this one (only filled by the characters list)
    hasLinkedParent?: boolean;
}

export type {
    CharacterResponse
};