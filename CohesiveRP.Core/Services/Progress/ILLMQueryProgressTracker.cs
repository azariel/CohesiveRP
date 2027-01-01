using CohesiveRP.Storage.DataAccessLayer.AIQueries;
using CohesiveRP.Storage.DataAccessLayer.Settings.LLMProviders;

namespace CohesiveRP.Core.Services.Progress
{
    public interface ILLMQueryProgressTracker
    {
        Task StartAsync(BackgroundQueryDbModel backgroundQuery, LLMProviderConfig provider, int promptLength);

        void AddGenerated(string backgroundQueryId, string chunk);

        void Stop(string backgroundQueryId, bool succeeded);

        /// <summary>Null when the query isn't currently running against an inference server.</summary>
        LLMQueryProgress Get(string backgroundQueryId);
    }
}
