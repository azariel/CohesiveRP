using CohesiveRP.Common.Diagnostics;
using CohesiveRP.Common.Serialization;
using CohesiveRP.Common.Utils.Parsers;
using CohesiveRP.Core.LLMProviderManager;
using CohesiveRP.Core.LLMProviderProcessors.Pathfinder.CharactersMutations.BusinessObjects;
using CohesiveRP.Core.PromptContext.Abstractions;
using CohesiveRP.Core.PromptContext.Builders;
using CohesiveRP.Core.PromptContext.Builders.Pathfinder.CharactersMutations;
using CohesiveRP.Core.Services;
using CohesiveRP.Core.Services.Summary;
using CohesiveRP.Storage.DataAccessLayer.AIQueries;
using CohesiveRP.Storage.DataAccessLayer.BackgroundQueries.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.Pathfinder.CharacterSheetInstances.BusinessObjects;
using CohesiveRP.Storage.DTOs;
using CohesiveRP.Storage.QueryModels.Chat;

namespace CohesiveRP.Core.LLMProviderProcessors.Pathfinder.CharactersMutations
{
    /// <summary>
    /// Updates how one character remembers and feels about the other characters and the player (see <see cref="CharacterRelationshipMerger"/> for the merge rules).
    /// </summary>
    public class CharacterRelationshipUpdateLLMQueryProcessor : LLMQueryProcessor
    {
        public CharacterRelationshipUpdateLLMQueryProcessor(
            ChatCompletionPresetType completionPresetType,
            BackgroundQuerySystemTags tag,
            BackgroundQueryDbModel backgroundQueryDbModel,
            IPromptContextBuilderFactory contextBuilderFactory,
            IPromptContextElementBuilderFactory promptContextElementBuilderFactory,
            IStorageService storageService,
            IHttpLLMApiProviderService httpLLMApiProviderService,
            ISummaryService summaryService) : base(
                completionPresetType,
                tag,
                backgroundQueryDbModel,
                contextBuilderFactory,
                promptContextElementBuilderFactory,
                storageService,
                httpLLMApiProviderService,
                summaryService)
        {
        }

        private CharacterRelationshipUpdateShareableLinkValue GetLinkValue()
        {
            IShareableContextLink shareableContextLink = promptContext?.ShareableContextLinks?.FirstOrDefault(f => f.LinkedBuilder is PromptContextCharacterRelationshipUpdateBuilder);
            return shareableContextLink?.Value as CharacterRelationshipUpdateShareableLinkValue;
        }

        public override async Task ProcessQueryAsync()
        {
            // Nothing to analyze (character gone, no target, no stable message left): skip the LLM call
            if (backgroundQueryDbModel.Status == BackgroundQueryStatus.InProgress && GetLinkValue() == null)
            {
                LoggingManager.LogToFile("5b0d7c3e-91a4-4e6f-8c2d-3f7a1e9b4d60", $"Relationship update [{backgroundQueryDbModel.BackgroundQueryId}] has nothing to analyze. Skipping the LLM call.", logVerbosity: LoggingManager.LogVerbosity.Verbose);
                backgroundQueryDbModel.EndFocusedGenerationDateTimeUtc = DateTime.UtcNow;
                backgroundQueryDbModel.Status = BackgroundQueryStatus.Completed;
                return;
            }

            await base.ProcessQueryAsync();
        }

        private static CharacterRelationshipUpdateTargetValue FindTarget(List<CharacterRelationshipUpdateTargetValue> targets, string targetName)
        {
            if (string.IsNullOrWhiteSpace(targetName) || targets == null)
            {
                return null;
            }

            string name = targetName.Trim();
            var exact = targets.FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase));
            if (exact != null)
            {
                return exact;
            }

            // The model may only give a first name. Accept it only when it points to a single target.
            var byFirstName = targets.Where(w => string.Equals(w.Name.Split(' ')[0], name, StringComparison.OrdinalIgnoreCase)).ToList();
            return byFirstName.Count == 1 ? byFirstName[0] : null;
        }

        private static RelationshipMemory FindMemory(CharacterSheetInstance owner, CharacterRelationshipUpdateTargetValue target)
        {
            return owner.RelationshipMemories?.FirstOrDefault(f =>
                (!string.IsNullOrWhiteSpace(target.TargetCharacterId) && f.TargetCharacterId == target.TargetCharacterId) ||
                (!string.IsNullOrWhiteSpace(target.TargetPersonaId) && f.TargetPersonaId == target.TargetPersonaId));
        }

        public override async Task<bool> ProcessCompletedQueryAsync()
        {
            // Completed without an LLM call, see ProcessQueryAsync
            if (backgroundQueryDbModel?.Status == BackgroundQueryStatus.Completed)
            {
                return true;
            }

            if (!await base.ProcessCompletedQueryAsync())
            {
                backgroundQueryDbModel.Content = null;
                backgroundQueryDbModel.Status = BackgroundQueryStatus.Pending;// re-queue
                backgroundQueryDbModel.RetryCount++;
                return false;
            }

            try
            {
                CharacterRelationshipUpdateShareableLinkValue linkValue = GetLinkValue();
                if (linkValue == null || string.IsNullOrWhiteSpace(linkValue.CharacterSheetInstanceId))
                {
                    LoggingManager.LogToFile("c8e2a4f1-6b3d-4d95-a07e-5f1b9c3d7a28", $"No valid ShareableContextLink of type [{nameof(PromptContextCharacterRelationshipUpdateBuilder)}] found.");
                    backgroundQueryDbModel.Status = BackgroundQueryStatus.Error;
                    return false;
                }

                string rawOutput = messages.First().Content;
                string responseJson = LLMResponseParser.ParseOnlyJson(rawOutput);
                CharacterRelationshipUpdateLLMResponse response = JsonCommonSerializer.DeserializeFromString<CharacterRelationshipUpdateLLMResponse>(responseJson);

                // Raw and parsed output of every run, to tune the prompt on small models
                LoggingManager.LogToFile("e17f5a09-2c4b-48d6-b3a1-9d0c6e8f2b57", $"Relationship update [{backgroundQueryDbModel.BackgroundQueryId}] for character instance [{linkValue.CharacterSheetInstanceId}]. Raw output: [{rawOutput}]. Parsed: [{JsonCommonSerializer.SerializeToString(response)}].", logVerbosity: LoggingManager.LogVerbosity.Verbose);

                // An answer without the list is unreadable, not "nothing happened" (an empty list is a valid answer): analyze the window again a few times before giving up on it
                bool isAnswerReadable = response?.RelationshipUpdates != null;
                if (!isAnswerReadable && backgroundQueryDbModel.RetryCount < CharacterRelationshipConstants.MAX_UNREADABLE_ANSWER_RETRIES)
                {
                    LoggingManager.LogToFile("a4c7e2b9-5d18-4f03-96ab-0e3f8d1c7b52", $"Relationship update [{backgroundQueryDbModel.BackgroundQueryId}] answer had no relationshipUpdates list. Task will be set to Pending status for re-generation.");
                    backgroundQueryDbModel.Content = null;
                    backgroundQueryDbModel.Status = BackgroundQueryStatus.Pending;
                    backgroundQueryDbModel.RetryCount++;
                    return false;
                }

                bool hasOwner = false;
                bool alreadyApplied = false;
                bool updateResult = await storageService.MutateCharacterSheetInstancesAsync(backgroundQueryDbModel.ChatId, characterSheetInstancesObj =>
                {
                    CharacterSheetInstance owner = characterSheetInstancesObj?.CharacterSheetInstances?.FirstOrDefault(f => f.CharacterSheetInstanceId == linkValue.CharacterSheetInstanceId);
                    if (owner == null)
                    {
                        return Task.FromResult(false);
                    }

                    hasOwner = true;

                    // Same window already applied (a retry after a crash, or a duplicate query)
                    if (owner.LastRelationshipCheckMessageId == linkValue.LastIncludedMessageId)
                    {
                        alreadyApplied = true;
                        return Task.FromResult(false);
                    }

                    owner.RelationshipMemories ??= new();

                    // Every pair analyzed in this run ages its defining moments, whether or not the model reported something. An unreadable answer analyzed nothing.
                    if (isAnswerReadable)
                    {
                        foreach (var analyzedTarget in linkValue.Targets ?? new())
                        {
                            RelationshipMemory analyzedMemory = FindMemory(owner, analyzedTarget);
                            CharacterRelationshipMerger.AgeDefiningMoments(analyzedMemory);
                        }
                    }

                    // One interaction per target and run, whatever the model repeated
                    HashSet<CharacterRelationshipUpdateTargetValue> mergedTargets = new();
                    foreach (var update in response?.RelationshipUpdates ?? new())
                    {
                        CharacterRelationshipUpdateTargetValue target = FindTarget(linkValue.Targets, update?.TargetName);
                        if (target == null)
                        {
                            LoggingManager.LogToFile("3a9d6e20-f1b7-4c58-8e04-b2d7c5a91f36", $"Relationship update [{backgroundQueryDbModel.BackgroundQueryId}] named an unknown target [{update?.TargetName}]. Discarding that entry.");
                            continue;
                        }

                        if (!mergedTargets.Add(target))
                        {
                            LoggingManager.LogToFile("d6b1f4a8-3c92-4e07-a5d0-7b2e9c8f1a43", $"Relationship update [{backgroundQueryDbModel.BackgroundQueryId}] reported target [{target.Name}] more than once. Discarding the repeated entry.");
                            continue;
                        }

                        // The model saw short defining moment ids, the merger works with the real ones (an unknown id stays as is and is ignored there)
                        foreach (var revision in update.DefiningMomentRevisions ?? new())
                        {
                            if (!string.IsNullOrWhiteSpace(revision?.DefiningMomentId) && linkValue.DefiningMomentIds != null && linkValue.DefiningMomentIds.TryGetValue(revision.DefiningMomentId.Trim(), out string realId))
                            {
                                revision.DefiningMomentId = realId;
                            }
                        }

                        RelationshipMemory memory = FindMemory(owner, target);

                        bool isNewMemory = memory == null;
                        memory ??= new RelationshipMemory { TargetCharacterId = target.TargetCharacterId, TargetPersonaId = target.TargetPersonaId };

                        if (CharacterRelationshipMerger.Merge(memory, update, linkValue.LastIncludedMessageId, linkValue.InRoleplayDateTime) && isNewMemory)
                        {
                            owner.RelationshipMemories.Add(memory);
                        }
                    }

                    // Whether or not anything changed, this window was checked
                    owner.LastRelationshipCheckMessageId = linkValue.LastIncludedMessageId;
                    return Task.FromResult(true);
                });

                if (!hasOwner)
                {
                    backgroundQueryDbModel.Status = BackgroundQueryStatus.Error;
                    return false;
                }

                if (!updateResult && !alreadyApplied)
                {
                    LoggingManager.LogToFile("9f4b1d7a-0e63-4a2c-b58d-6c1e3a7f9d02", $"Couldn't complete backgroundTask [{backgroundQueryDbModel.BackgroundQueryId}] of Type [{tag}]. Couldn't update characterSheetInstances tied to chatId [{backgroundQueryDbModel.ChatId}] in storage.");
                    backgroundQueryDbModel.Content = null;
                    backgroundQueryDbModel.Status = BackgroundQueryStatus.Pending;
                    backgroundQueryDbModel.RetryCount++;
                    return false;
                }

                backgroundQueryDbModel.EndFocusedGenerationDateTimeUtc = DateTime.UtcNow;
                backgroundQueryDbModel.Status = BackgroundQueryStatus.Completed;
                return true;
            } catch (Exception e)
            {
                LoggingManager.LogToFile("7d2e8b5c-4a19-4f60-9c3b-1e5a7d0f8b64", $"Couldn't complete backgroundTask [{backgroundQueryDbModel.BackgroundQueryId}]. Task will be set to Pending status for re-generation.", e);
                backgroundQueryDbModel.Content = null;
                backgroundQueryDbModel.Status = BackgroundQueryStatus.Pending;
                backgroundQueryDbModel.RetryCount++;
                return false;
            }
        }
    }
}
