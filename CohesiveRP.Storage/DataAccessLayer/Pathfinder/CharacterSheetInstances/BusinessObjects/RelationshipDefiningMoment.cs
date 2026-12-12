using System.Text.Json.Serialization;

namespace CohesiveRP.Storage.DataAccessLayer.Pathfinder.CharacterSheetInstances.BusinessObjects
{
    /// <summary>
    /// One of the strongest interactions of a relationship. It can be revised as the story changes the relationship.
    /// </summary>
    public class RelationshipDefiningMoment
    {
        [JsonPropertyName("definingMomentId")]
        public string DefiningMomentId { get; set; }

        [JsonPropertyName("summary")]
        public string Summary { get; set; }

        [JsonPropertyName("impact")]
        public int Impact { get; set; }// 1 to 10

        [JsonPropertyName("lastMessageId")]
        public string LastMessageId { get; set; }// latest message of the event this moment covers

        [JsonPropertyName("inRoleplayDateTime")]
        public string InRoleplayDateTime { get; set; }

        [JsonPropertyName("updatesSinceTouched")]
        public int UpdatesSinceTouched { get; set; }// relationship updates of this pair since it was added or last revised, the older it gets the less it counts
    }
}
