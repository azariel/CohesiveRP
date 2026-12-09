using System.Net;
using System.Text.Json.Serialization;
using CohesiveRP.Common.WebApi;

namespace CohesiveRP.Core.WebApi.ResponseDtos.Characters
{
    public class CharacterLinksResponseDto : IWebApiResponseDto
    {
        [JsonConverter(typeof(JsonNumberEnumConverter<HttpStatusCode>))]
        [JsonPropertyName("code")]
        public HttpStatusCode HttpResultCode { get; set; }

        // The characters added to the chats created from this character
        [JsonPropertyName("linkedCharacterIds")]
        public List<string> LinkedCharacterIds { get; set; }

        // The characters that link to this character (derived, read-only)
        [JsonPropertyName("parentCharacterIds")]
        public List<string> ParentCharacterIds { get; set; }
    }
}
