using System.Text.Json.Serialization;
using CohesiveRP.Common.WebApi;
using CohesiveRP.Storage.DataAccessLayer.Characters.BusinessObjects;

namespace CohesiveRP.Core.WebApi.RequestDtos.Characters
{
    public class UpdateCharacterRequestDto : IWebApiRequestDto
    {
        [JsonPropertyName("characterId")]
        public string CharacterId { get; set; }

        [JsonPropertyName("characterName")]
        public string CharacterName { get; set; }

        [JsonPropertyName("creatorNotes")]
        public string CreatorNotes { get; set; }

        [JsonPropertyName("characterDescription")]
        public string CharacterDescription { get; set; }

        [JsonPropertyName("includeDescriptionInPrompt")]
        public bool IncludeDescriptionInPrompt { get; set; }

        [JsonPropertyName("tags")]
        public string[] Tags { get; set; }

        [JsonPropertyName("creator")]
        public string Creator { get; set; }

        [JsonPropertyName("scenario")]
        public string Scenario { get; set; }

        [JsonPropertyName("personality")]
        public string Personality { get; set; }

        [JsonPropertyName("firstMessage")]
        public string FirstMessage { get; set; }

        [JsonPropertyName("alternateGreetings")]
        public string[] AlternateGreetings { get; set; }

        [JsonPropertyName("imageGenerationConfiguration")]
        public CharacterImageGenerationConfiguration ImageGenerationConfiguration { get; set; }

        [JsonPropertyName("conciseDescription")]
        public string ConciseDescription { get; set; }
    }
}
