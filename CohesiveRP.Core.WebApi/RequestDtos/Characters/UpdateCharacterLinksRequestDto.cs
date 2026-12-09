using System.Text.Json.Serialization;
using CohesiveRP.Common.WebApi;

namespace CohesiveRP.Core.WebApi.RequestDtos.Characters
{
    public class UpdateCharacterLinksRequestDto : IWebApiRequestDto
    {
        [JsonPropertyName("characterIds")]
        public List<string> CharacterIds { get; set; }
    }
}
