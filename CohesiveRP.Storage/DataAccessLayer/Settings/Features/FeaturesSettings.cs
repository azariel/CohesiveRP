using System.Text.Json.Serialization;

namespace CohesiveRP.Storage.DataAccessLayer.Settings.Features
{
    public class FeaturesSettings
    {
        [JsonPropertyName("devMode")]
        public bool DevMode { get; set; }

        [JsonPropertyName("enableRelevantSummariesFeature")]
        public bool EnableRelevantSummariesFeature { get; set; }

        [JsonPropertyName("enabledComfyUI")]
        public bool EnableComfyUI { get; set; } = false;

        [JsonPropertyName("enableCharacterCardRefinements")]
        public bool EnableCharacterCardRefinements { get; set; } = false;
    }
}
