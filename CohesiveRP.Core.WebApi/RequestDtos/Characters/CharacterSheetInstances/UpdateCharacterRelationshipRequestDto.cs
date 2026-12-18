using System.Text.Json.Serialization;
using CohesiveRP.Common.WebApi;
using CohesiveRP.Storage.DataAccessLayer.Pathfinder.CharacterSheetInstances.BusinessObjects;

namespace CohesiveRP.Core.WebApi.RequestDtos.Characters.CharacterSheetInstances
{
    /// <summary>
    /// Manual edit of one relationship of a character. Exactly one of the target ids is set.
    /// </summary>
    public class UpdateCharacterRelationshipRequestDto : IWebApiRequestDto
    {
        [JsonPropertyName("chatId")]
        public string ChatId { get; set; }

        [JsonPropertyName("characterId")]
        public string CharacterId { get; set; }

        [JsonPropertyName("targetCharacterId")]
        public string TargetCharacterId { get; set; }

        [JsonPropertyName("targetPersonaId")]
        public string TargetPersonaId { get; set; }

        /// <summary>
        /// Version of the relationship the edit started from. The edit is refused when the stored relationship has changed since. Not checked when empty.
        /// </summary>
        [JsonPropertyName("expectedVersion")]
        public string ExpectedVersion { get; set; }

        [JsonPropertyName("latentMood")]
        public string LatentMood { get; set; }

        [JsonPropertyName("olderInteractionsSummary")]
        public string OlderInteractionsSummary { get; set; }

        [JsonPropertyName("recentInteractions")]
        public List<RelationshipInteraction> RecentInteractions { get; set; }

        [JsonPropertyName("definingMoments")]
        public List<RelationshipDefiningMoment> DefiningMoments { get; set; }
    }
}
