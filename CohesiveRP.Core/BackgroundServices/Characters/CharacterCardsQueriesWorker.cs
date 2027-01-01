using CohesiveRP.Common.Diagnostics;
using CohesiveRP.Core.LLMProviderProcessors.CharacterRefinement;
using CohesiveRP.Core.Services;
using CohesiveRP.Storage.DataAccessLayer.CharacterCardsRefinements;
using CohesiveRP.Storage.DataAccessLayer.CharacterCardsRefinements.BusinessObjects;
using Microsoft.Extensions.Hosting;

namespace CohesiveRP.Core.WebApi.BackgroundServices.Characters
{
    public class CharacterCardsQueriesWorker : BackgroundService
    {
        const int ERROR_DELAY_MS = 30000;
        const int STANDARD_DELAY_MS = 10000;
        private IStorageService storageService;
        private ICharacterCardRefinementLLMQueryProcessor refinementProcessor;

        public CharacterCardsQueriesWorker(
            IStorageService storageService,
            ICharacterCardRefinementLLMQueryProcessor refinementProcessor
        )
        {
            this.storageService = storageService;
            this.refinementProcessor = refinementProcessor;
        }
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var config = await storageService.GetGlobalSettingsAsync();
            if(!config.FeaturesSettings.EnableCharacterCardRefinements)
            {
                return;
            }

            while (true)
            {
                try
                {
                    if(stoppingToken.IsCancellationRequested)
                        return;

                    // Check if there's any available query to process
                    var lockedQuery = await LockNextPendingQueryIfAnyAsync();

                    if (lockedQuery == null)
                    {
                        await Task.Delay(STANDARD_DELAY_MS, stoppingToken);
                        continue;
                    }

                    await ProcessBackgroundQueryAsync(lockedQuery);

                } catch (Exception e)
                {
                    LoggingManager.LogToFile("f7512793-095b-4a13-9ed7-0f41ceef52bb", $"Unhandled error in [{nameof(CharacterCardsQueriesWorker)}].", e);
                    await Task.Delay(ERROR_DELAY_MS, stoppingToken);
                }
            }
        }

        private async Task ProcessBackgroundQueryAsync(CharacterCardRefinementDbModel selectedQuery)
        {
            if (selectedQuery == null)
            {
                return;
            }

            var result = await RunQueryAgainstLLMAsync(selectedQuery);
            selectedQuery.Status = result switch
            {
                CharacterCardRefinementResult.Completed => CharacterCardRefinementStatus.Completed,
                CharacterCardRefinementResult.Retry => CharacterCardRefinementStatus.Pending,
                _ => CharacterCardRefinementStatus.Error,
            };

            if (!await storageService.UpdateCharacterCardRefinementQueryAsync(selectedQuery))
            {
                LoggingManager.LogToFile("279cb780-a03c-481c-bce3-00f31335935f", $"Failed to update background status of CharacterCardRefinement query [{selectedQuery.CharacterCardRefinementQueryId}] to [{selectedQuery.Status}].");
            }

            if (result == CharacterCardRefinementResult.Retry)
            {
                // The LLM provider is busy or down: wait before picking that query again
                await Task.Delay(STANDARD_DELAY_MS);
            }
        }

        private async Task<CharacterCardRefinementResult> RunQueryAgainstLLMAsync(CharacterCardRefinementDbModel selectedQuery)
        {
            try
            {
                return await refinementProcessor.ProcessAsync(selectedQuery);
            } catch (Exception e)
            {
                LoggingManager.LogToFile("3c8e5a71-9d42-4b06-a1f3-72e0b6d94c58", $"Unhandled error whilst refining the character card with query [{selectedQuery.CharacterCardRefinementQueryId}].", e);
                return CharacterCardRefinementResult.Failed;
            }
        }

        /// <summary>
        /// Not really locking the row in storage, but 'reserving it'
        /// </summary>
        private async Task<CharacterCardRefinementDbModel> LockNextPendingQueryIfAnyAsync()
        {
            // The whole character refinement tasks must never block the background queries
            var allBackgroundQueries = await storageService.GetPendingOrProcessingBackgroundQueryAsync();
            if (allBackgroundQueries.Length > 0)
            {
                return null;
            }

            var allProcessingQueries = await storageService.GetCharacterCardRefinementQueriesAsync(g => g.Status == CharacterCardRefinementStatus.Processing);
            if (allProcessingQueries == null || allProcessingQueries.Length > 0)
            {
                // Limit the amount of queries running in parallel to a single one
                // TODO: this should instead check the available LLM providers to see if there's an idled one
                return null;
            }

            // Queries in Error are final: they neither retry nor block the queries that depend on them
            var allPendingQueries = await storageService.GetCharacterCardRefinementQueriesAsync(g => g.Status == CharacterCardRefinementStatus.Pending);
            if (allPendingQueries == null || allPendingQueries.Length <= 0)
            {
                return null;
            }

            // Oldest first, skipping the queries that wait on a pending query of the same character
            var selectedQuery = allPendingQueries.OrderBy(o => o.CreatedAtUtc).FirstOrDefault(query =>
                query.DependenciesTags == null || !allPendingQueries.Any(a =>
                    a.CharacterCardRefinementQueryId != query.CharacterCardRefinementQueryId && // Not the same query
                    a.CharacterId == query.CharacterId && // Same character
                    a.Tags != null && query.DependenciesTags.Any(an => a.Tags.Contains(an))));// The other query carries one of our dependency tags

            if (selectedQuery == null)
            {
                return null;
            }

            selectedQuery.Status = CharacterCardRefinementStatus.Processing;

            if (!await storageService.UpdateCharacterCardRefinementQueryAsync(selectedQuery))
            {
                LoggingManager.LogToFile("6e6732c2-f98a-47cb-a335-715bc709e2e2", $"Failed to update background status of CharacterCardRefinement query [{selectedQuery.CharacterCardRefinementQueryId}] to [{CharacterCardRefinementStatus.Processing}]. Ignoring this query.");
                return null;
            }

            return selectedQuery;
        }
    }
}