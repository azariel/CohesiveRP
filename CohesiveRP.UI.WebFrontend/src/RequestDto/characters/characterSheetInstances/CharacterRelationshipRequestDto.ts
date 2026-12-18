import type { RelationshipDefiningMoment, RelationshipInteraction } from "../../../ResponsesDto/characters/characterSheetInstances/CharacterRelationshipsResponseDto";

interface CharacterRelationshipRequestDto {
  chatId: string;
  characterId: string;
  targetCharacterId?: string;
  targetPersonaId?: string;
  expectedVersion?: string;
  latentMood?: string;
  olderInteractionsSummary?: string;
  recentInteractions: RelationshipInteraction[];
  definingMoments: RelationshipDefiningMoment[];
}

export type {
  CharacterRelationshipRequestDto
};
