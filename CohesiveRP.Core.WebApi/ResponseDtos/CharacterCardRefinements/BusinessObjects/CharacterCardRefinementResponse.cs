using System.Text.Json.Serialization;

namespace CohesiveRP.Core.WebApi.ResponseDtos.CharacterCardRefinements.BusinessObjects
{
    public class CharacterCardRefinementResponse
    {
        [JsonPropertyName("characterCardRefinementQueryId")]
        public string CharacterCardRefinementQueryId { get; set; }

        [JsonPropertyName("characterId")]
        public string CharacterId { get; set; }

        /// <summary>
        /// CharacterCardRefinementStatus name: Pending, Processing, Completed or Error.
        /// </summary>
        [JsonPropertyName("status")]
        public string Status { get; set; }

        /// <summary>
        /// CharacterCardRefinementTaskTag name: the field this task refines.
        /// </summary>
        [JsonPropertyName("tags")]
        public List<string> Tags { get; set; }

        [JsonPropertyName("metadata")]
        public string Metadata { get; set; }
    }
}
