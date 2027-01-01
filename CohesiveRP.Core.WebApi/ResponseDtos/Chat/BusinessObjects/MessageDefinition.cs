using System.Net;
using System.Text.Json.Serialization;
using CohesiveRP.Common.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.Messages.BusinessObjects;

namespace CohesiveRP.Core.WebApi.ResponseDtos.Chat.BusinessObjects
{
    public class MessageDefinition
    {
        [JsonPropertyName("messageId")]
        public string MessageId { get; set; }

        [JsonPropertyName("content")]
        public string Content { get; set; }

        [JsonPropertyName("thinkingContent")]
        public string ThinkingContent { get; set; }

        [JsonConverter(typeof(JsonNumberEnumConverter<MessageSourceType>))]

        [JsonPropertyName("sourceType")]
        public MessageSourceType SourceType { get; set; }

        [JsonPropertyName("createdAtUtc")]
        public DateTime CreatedAtUtc { get; set; }

        [JsonPropertyName("messageIndex")]
        public int MessageIndex { get; set; }

        [JsonPropertyName("summarized")]
        public bool Summarized { get; set; }

        [JsonPropertyName("characterId")]
        public string CharacterId { get; set; }

        [JsonPropertyName("characterName")]
        public string CharacterName { get; set; }

        [JsonPropertyName("personaId")]
        public string PersonaId { get; set; }

        [JsonPropertyName("personaName")]
        public string PersonaName { get; set; }

        [JsonPropertyName("characterAvatars")]
        public CharacterAvatarDefinition[] CharacterAvatars { get; set; }

        [JsonPropertyName("inRoleplayDateTime")]
        public DateTime? InRoleplayDateTime { get; set; }

        [JsonPropertyName("startGenerationDateTimeUtc")]
        public DateTime? StartGenerationDateTimeUtc { get; set; }

        [JsonPropertyName("startFocusedGenerationDateTimeUtc")]
        public DateTime? StartFocusedGenerationDateTimeUtc { get; set; }

        [JsonPropertyName("endFocusedGenerationDateTimeUtc")]
        public DateTime? EndFocusedGenerationDateTimeUtc { get; set; }

        [JsonPropertyName("endPostGenerationDateTimeUtc")]
        public DateTime? EndPostGenerationDateTimeUtc { get; set; }
    }
}
