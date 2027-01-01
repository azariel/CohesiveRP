using System.Text.Json.Serialization;

namespace CohesiveRP.Core.Services.Progress
{
    /// <summary>
    /// Informative snapshot of a query currently running against an inference server.
    /// </summary>
    public class LLMQueryProgress
    {
        /// <summary>The server is reading the prompt: no token was received yet. The percent is a time-based estimate.</summary>
        public const string PHASE_PROMPT = "prompt";

        /// <summary>Tokens are streaming in. The percent compares the reply so far with the usual reply length.</summary>
        public const string PHASE_GENERATION = "generation";

        /// <summary>Non-streaming provider: only the elapsed time is known.</summary>
        public const string PHASE_WAITING = "waiting";

        [JsonPropertyName("phase")]
        public string Phase { get; set; }

        /// <summary>From 1 to 99. Null when there is no history to compare with.</summary>
        [JsonPropertyName("percent")]
        public int? Percent { get; set; }

        [JsonPropertyName("elapsedMs")]
        public long ElapsedMs { get; set; }
    }
}
