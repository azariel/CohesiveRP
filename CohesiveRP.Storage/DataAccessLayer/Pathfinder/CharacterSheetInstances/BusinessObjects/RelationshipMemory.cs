using System.Text.Json.Serialization;

namespace CohesiveRP.Storage.DataAccessLayer.Pathfinder.CharacterSheetInstances.BusinessObjects
{
    /// <summary>
    /// One character's own view of one target (another character or the persona). Exactly one target id is set.
    /// </summary>
    public class RelationshipMemory
    {
        [JsonPropertyName("targetCharacterId")]
        public string TargetCharacterId { get; set; }

        [JsonPropertyName("targetPersonaId")]
        public string TargetPersonaId { get; set; }

        [JsonPropertyName("recentInteractions")]
        public List<RelationshipInteraction> RecentInteractions { get; set; } = new();// capped, newest last

        [JsonPropertyName("olderInteractionsSummary")]
        public string OlderInteractionsSummary { get; set; }

        [JsonPropertyName("latentMood")]
        public string LatentMood { get; set; }// how the owner will feel and act the next time they meet the target

        [JsonPropertyName("definingMoments")]
        public List<RelationshipDefiningMoment> DefiningMoments { get; set; } = new();// capped, best score first (see CharacterRelationshipMerger.GetDefiningMomentScore)
    }
}
