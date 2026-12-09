import type { ServerApiResponseDto } from "../ServerApiResponseDto";

interface CharacterLinksResponseDto extends ServerApiResponseDto {
    // Characters added to every new chat created from the character
    linkedCharacterIds: string[] | null,
    // Characters that link to the character (read-only)
    parentCharacterIds: string[] | null,
}

export type {
    CharacterLinksResponseDto
};
