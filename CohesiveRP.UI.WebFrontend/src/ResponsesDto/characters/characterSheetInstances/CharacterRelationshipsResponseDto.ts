import type { ServerApiResponseDto } from "../../ServerApiResponseDto";

interface RelationshipInteraction {
  summary?: string;
  lastMessageId?: string;
  inRoleplayDateTime?: string;
}

interface RelationshipDefiningMoment {
  definingMomentId?: string;
  summary?: string;
  impact: number;
  lastMessageId?: string;
  inRoleplayDateTime?: string;
  updatesSinceTouched: number;
}

interface CharacterRelationship {
  targetCharacterId?: string;
  targetPersonaId?: string;
  version?: string;
  targetName: string;
  isPersona: boolean;
  latentMood?: string;
  olderInteractionsSummary?: string;
  recentInteractions: RelationshipInteraction[];
  definingMoments: RelationshipDefiningMoment[];
}

interface CharacterRelationshipsResponseDto extends ServerApiResponseDto {
  characterSheetInstanceId?: string;
  relationships: CharacterRelationship[];
}

export type {
  RelationshipInteraction,
  RelationshipDefiningMoment,
  CharacterRelationship,
  CharacterRelationshipsResponseDto
};
