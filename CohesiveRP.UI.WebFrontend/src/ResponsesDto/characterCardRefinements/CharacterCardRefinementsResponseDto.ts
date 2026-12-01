import type { ServerApiResponseDto } from "../ServerApiResponseDto";
import type { CharacterCardRefinementResponse } from "./CharacterCardRefinementResponse";

interface CharacterCardRefinementsResponseDto extends ServerApiResponseDto {
    refinements: CharacterCardRefinementResponse[];
}

export type {
    CharacterCardRefinementsResponseDto
};
