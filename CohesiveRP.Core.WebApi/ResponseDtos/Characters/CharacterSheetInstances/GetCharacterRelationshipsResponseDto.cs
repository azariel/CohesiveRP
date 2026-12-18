using System.Net;
using System.Text.Json.Serialization;
using CohesiveRP.Common.WebApi;
using CohesiveRP.Storage.DataAccessLayer.Pathfinder.CharacterSheetInstances.BusinessObjects;

namespace CohesiveRP.Core.WebApi.ResponseDtos.Characters.CharacterSheetInstances
{
    public class GetCharacterRelationshipsResponseDto : IWebApiResponseDto
    {
        [JsonConverter(typeof(JsonNumberEnumConverter<HttpStatusCode>))]
        [JsonPropertyName("code")]
        public HttpStatusCode HttpResultCode { get; set; }

        [JsonPropertyName("characterSheetInstanceId")]
        public string CharacterSheetInstanceId { get; set; }

        [JsonPropertyName("relationships")]
        public List<CharacterRelationshipResponseItem> Relationships { get; set; } = new();
    }

    /// <summary>
    /// One character's view of one target, with the target resolved to a name.
    /// </summary>
    public class CharacterRelationshipResponseItem
    {
        [JsonPropertyName("targetCharacterId")]
        public string TargetCharacterId { get; set; }

        [JsonPropertyName("targetPersonaId")]
        public string TargetPersonaId { get; set; }

        /// <summary>
        /// Fingerprint of the content, sent back with an edit so the server can refuse it when the relationship changed in the meantime.
        /// </summary>
        [JsonPropertyName("version")]
        public string Version { get; set; }

        [JsonPropertyName("targetName")]
        public string TargetName { get; set; }

        [JsonPropertyName("isPersona")]
        public bool IsPersona { get; set; }

        [JsonPropertyName("latentMood")]
        public string LatentMood { get; set; }

        [JsonPropertyName("olderInteractionsSummary")]
        public string OlderInteractionsSummary { get; set; }

        [JsonPropertyName("recentInteractions")]
        public List<RelationshipInteraction> RecentInteractions { get; set; } = new();

        [JsonPropertyName("definingMoments")]
        public List<RelationshipDefiningMoment> DefiningMoments { get; set; } = new();
    }
}
