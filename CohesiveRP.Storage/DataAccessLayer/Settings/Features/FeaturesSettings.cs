using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace CohesiveRP.Storage.DataAccessLayer.Settings.Features
{
    public class FeaturesSettings
    {
        [JsonPropertyName("enableRelevantSummariesFeature")]
        public bool EnableRelevantSummariesFeature { get; set; }

        [JsonPropertyName("enabledComfyUI")]
        public bool EnableComfyUI { get; set; } = false;

        [JsonPropertyName("enableCharacterCardRefinements")]
        public bool EnableCharacterCardRefinements { get; set; } = false;
    }
}
