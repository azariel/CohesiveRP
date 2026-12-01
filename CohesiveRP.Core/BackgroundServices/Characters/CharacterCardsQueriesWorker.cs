using CohesiveRP.Common.Diagnostics;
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

        public CharacterCardsQueriesWorker(
            IStorageService storageService
        )
        {
            this.storageService = storageService;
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
                    var (lockedQuery, originalStatus) = await LockNextPendingQueryIfAnyAsync();

                    if (lockedQuery == null)
                    {
                        await Task.Delay(STANDARD_DELAY_MS, stoppingToken);
                        continue;
                    }

                    await ProcessBackgroundQueryAsync(lockedQuery, originalStatus);

                } catch (Exception e)
                {
                    LoggingManager.LogToFile("f7512793-095b-4a13-9ed7-0f41ceef52bb", $"Unhandled error in [{nameof(CharacterCardsQueriesWorker)}].", e);
                    await Task.Delay(ERROR_DELAY_MS, stoppingToken);
                }
            }
        }

        private async Task ProcessBackgroundQueryAsync(CharacterCardRefinementDbModel selectedQuery, CharacterCardRefinementStatus originalStatus)
        {
            if (selectedQuery == null)
            {
                return;
            }

            bool result = await RunQueryAgainstLLMAsync(selectedQuery, originalStatus);
            if (!result)
            {
                selectedQuery.Status = CharacterCardRefinementStatus.Error;
                if (!await storageService.UpdateCharacterCardRefinementQueryAsync(selectedQuery))
                {
                    LoggingManager.LogToFile("279cb780-a03c-481c-bce3-00f31335935f", $"Failed to update background status of CharacterCardRefinement query [{selectedQuery.CharacterCardRefinementQueryId}] to [{CharacterCardRefinementStatus.Error}].");
                    return;
                }

                return;
            }

            selectedQuery.Status = CharacterCardRefinementStatus.Completed;
            if (!await storageService.UpdateCharacterCardRefinementQueryAsync(selectedQuery))
            {
                LoggingManager.LogToFile("10bc8494-6ee7-49ea-9daa-2a22ba0d1f95", $"Failed to update background status of CharacterCardRefinement query [{selectedQuery.CharacterCardRefinementQueryId}] to [{CharacterCardRefinementStatus.Completed}].");
                return;
            }

            return;
        }

        private async Task<bool> RunQueryAgainstLLMAsync(CharacterCardRefinementDbModel selectedQuery, CharacterCardRefinementStatus originalStatus)
        {
            // TODO
            return false;
        }

        /// <summary>
        /// Not really locking the row in storage, but 'reserving it'
        /// </summary>
        private async Task<(CharacterCardRefinementDbModel, CharacterCardRefinementStatus)> LockNextPendingQueryIfAnyAsync()
        {
            var allProcessingQueries = await storageService.GetCharacterCardRefinementQueriesAsync(g => g.Status == CharacterCardRefinementStatus.Processing);
            if(allProcessingQueries.Length > 0)
            {
                // Limit the amount of queries running in parallel to a single one
                // TODO: this should instead check the available LLM providers to see if there's an idled one
                return (null, default);
            }

            var allPendingQueries = await storageService.GetCharacterCardRefinementQueriesAsync(g => g.Status == CharacterCardRefinementStatus.Pending || g.Status == CharacterCardRefinementStatus.Error);
            if (allPendingQueries == null || allPendingQueries.Length <= 0)
            {
                return (null, default);
            }

            allPendingQueries = allPendingQueries.OrderBy(o => o.Status).ThenBy(t => t.CreatedAtUtc).ToArray();

            List<CharacterCardRefinementDbModel> validQueries = new();
            foreach (var query in allPendingQueries)
            {
                if (query.DependenciesTags != null)
                {
                    if (allPendingQueries.Any(a =>
                        a.CharacterCardRefinementQueryId != query.CharacterCardRefinementQueryId && // Not the same query
                        query.DependenciesTags.Any(an => a.Tags.Contains(an) && // The dependency tag is present in the other query dependant tags
                        a.CharacterId == query.CharacterId)))// Same character, same dependency tag, different query
                    {
                        continue;// Skip this query, it has dependencies that are still in progress or pending
                    }
                }

                // Query is queuable
                if (query.Status == CharacterCardRefinementStatus.Pending)
                    validQueries.Add(query);
            }

            var selectedQuery = validQueries.First();
            var originalStatus = selectedQuery.Status;

            // change status
            selectedQuery.Status = CharacterCardRefinementStatus.Processing;

            if (!await storageService.UpdateCharacterCardRefinementQueryAsync(selectedQuery))
            {
                LoggingManager.LogToFile("6e6732c2-f98a-47cb-a335-715bc709e2e2", $"Failed to update background status of CharacterCardRefinement query [{selectedQuery.CharacterCardRefinementQueryId}] to [{CharacterCardRefinementStatus.Processing}]. Ignoring this query.");
                return (null, default);
            }

            return (selectedQuery, originalStatus);
        }
    }
}