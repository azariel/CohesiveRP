using System.Text.Json.Serialization;

namespace CohesiveRP.Storage.DataAccessLayer.Pathfinder.CharacterSheetInstances.BusinessObjects
{
    /// <summary>
    /// A summarized interaction between the owner of a relationship memory and its target.
    /// </summary>
    public class RelationshipInteraction
    {
        [JsonPropertyName("summary")]
        public string Summary { get; set; }

        [JsonPropertyName("lastMessageId")]
        public string LastMessageId { get; set; }// last message of the window this interaction was extracted from

        [JsonPropertyName("inRoleplayDateTime")]
        public string InRoleplayDateTime { get; set; }
    }
}
