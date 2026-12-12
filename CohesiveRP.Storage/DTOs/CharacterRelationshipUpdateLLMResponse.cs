using System.Text.Json.Serialization;
using CohesiveRP.Common.Utils.BusinessObjects;

namespace CohesiveRP.Storage.DTOs
{
    /// <summary>
    /// Changes-only answer of the relationship update for ONE tracked character (the owner), per target.
    /// </summary>
    public class CharacterRelationshipUpdateLLMResponse
    {
        [JsonSchemaRequired]
        [JsonPropertyName("relationshipUpdates")]
        public List<CharacterRelationshipUpdateEntry> RelationshipUpdates { get; set; }
    }

    public class CharacterRelationshipUpdateEntry
    {
        [JsonSchemaRequired]
        [JsonPropertyName("targetName")]
        public string TargetName { get; set; }

        [JsonPropertyName("newInteraction")]
        public CharacterRelationshipNewInteraction NewInteraction { get; set; }

        [JsonPropertyName("latentMood")]
        public string LatentMood { get; set; }

        [JsonPropertyName("olderInteractionsSummary")]
        public string OlderInteractionsSummary { get; set; }

        [JsonPropertyName("definingMomentRevisions")]
        public List<CharacterRelationshipDefiningMomentRevision> DefiningMomentRevisions { get; set; }
    }

    public class CharacterRelationshipNewInteraction
    {
        [JsonSchemaRequired]
        [JsonPropertyName("summary")]
        public string Summary { get; set; }

        [JsonSchemaRequired]
        [JsonPropertyName("impact")]
        public int Impact { get; set; }
    }

    public class CharacterRelationshipDefiningMomentRevision
    {
        [JsonSchemaRequired]
        [JsonPropertyName("definingMomentId")]
        public string DefiningMomentId { get; set; }

        [JsonPropertyName("summary")]
        public string Summary { get; set; }

        [JsonPropertyName("impact")]
        public int? Impact { get; set; }
    }
}
