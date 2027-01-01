using System.Text.Json.Serialization;
using CohesiveRP.Core.Services.LLMApiProvider.OpenAI.BusinessObjects.Request;

namespace CohesiveRP.Core.Services.LLMApiProvider.KoboldCpp
{
    public class KoboldCppChatCompletionRequestDto : OpenAIChatCompletionRequestDto
    {
        [JsonPropertyName("banned_strings")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string[] BannedStrings { get; set; }
    }
}
