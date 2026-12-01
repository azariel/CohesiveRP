using System.Net;
using System.Text.Json.Serialization;
using CohesiveRP.Common.WebApi;
using CohesiveRP.Core.WebApi.ResponseDtos.CharacterCardRefinements.BusinessObjects;

namespace CohesiveRP.Core.WebApi.ResponseDtos.CharacterCardRefinements
{
    public class CharacterCardRefinementsResponseDto : IWebApiResponseDto
    {
        [JsonConverter(typeof(JsonNumberEnumConverter<HttpStatusCode>))]
        [JsonPropertyName("code")]
        public HttpStatusCode HttpResultCode { get; set; }

        [JsonPropertyName("refinements")]
        public List<CharacterCardRefinementResponse> Refinements { get; set; } = new();
    }
}
