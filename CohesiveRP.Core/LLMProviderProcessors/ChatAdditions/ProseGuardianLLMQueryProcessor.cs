using CohesiveRP.Common.BusinessObjects;
using CohesiveRP.Common.Diagnostics;
using CohesiveRP.Core.LLMProviderManager;
using CohesiveRP.Core.LLMProviderProcessors.Queue;
using CohesiveRP.Core.PromptContext.Abstractions;
using CohesiveRP.Core.PromptContext.Builders;
using CohesiveRP.Core.Services;
using CohesiveRP.Core.Services.Summary;
using CohesiveRP.Storage.DataAccessLayer.AIQueries;
using CohesiveRP.Storage.DataAccessLayer.BackgroundQueries.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.ChatAdditions.ProseGuardian;
using CohesiveRP.Storage.DataAccessLayer.ChatAdditions.ProseGuardian.BusinessObjects;
using CohesiveRP.Storage.QueryModels.Chat;

namespace CohesiveRP.Core.LLMProviderProcessors.ChatAdditions
{
    public class ProseGuardianLLMQueryProcessor : LLMQueryProcessor
    {
        ILLMProviderProcessorQueuer LLMProviderProcessorQueuer;

        public ProseGuardianLLMQueryProcessor(
            ChatCompletionPresetType completionPresetType,
            BackgroundQuerySystemTags tag,
            BackgroundQueryDbModel backgroundQueryDbModel,
            IPromptContextBuilderFactory contextBuilderFactory,
            IPromptContextElementBuilderFactory promptContextElementBuilderFactory,
            IStorageService storageService,
            IHttpLLMApiProviderService httpLLMApiProviderService,
            ILLMProviderProcessorQueuer LLMProviderProcessorQueuer,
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
            this.LLMProviderProcessorQueuer = LLMProviderProcessorQueuer;
        }

        public override async Task<bool> InitializeAsync()
        {
            await StampEndOfPostGenerationAsync();
            return await base.InitializeAsync();
        }

        /// <summary>
        /// proseGuardian depends on every post step, so its start marks the end of the reply turn. The UI estimates the reply time with it.
        /// </summary>
        private async Task StampEndOfPostGenerationAsync()
        {
            // A replayed query (after a restart) starts long after the turn ended.
            if (backgroundQueryDbModel.Status != BackgroundQueryStatus.InProgress)
                return;

            try
            {
                var hotMessages = await storageService.GetAllHotMessagesAsync(backgroundQueryDbModel.ChatId);
                var reply = hotMessages?.Messages?.Where(w => w.SourceType == MessageSourceType.AI).MaxBy(m => m.CreatedAtUtc);

                // This query is queued right after its reply. An older reply means that one was deleted.
                if (reply == null || reply.EndPostGenerationDateTimeUtc != null || backgroundQueryDbModel.CreatedAtUtc - reply.CreatedAtUtc > TimeSpan.FromMinutes(1))
                    return;

                reply.EndPostGenerationDateTimeUtc = DateTime.UtcNow;
                await storageService.UpdateHotMessageAsync(backgroundQueryDbModel.ChatId, reply);
            } catch (Exception e)
            {
                LoggingManager.LogToFile("3d0f6a52-9c1e-4b7a-8e25-6f4b1a9d7c38", $"Couldn't save the end of the post generation steps for chat [{backgroundQueryDbModel.ChatId}]. Ignoring.", e);
            }
        }

        public override async Task<bool> ProcessCompletedQueryAsync()
        {
            if (!await base.ProcessCompletedQueryAsync())
            {
                backgroundQueryDbModel.Content = null;
                backgroundQueryDbModel.Status = BackgroundQueryStatus.Pending;// re-queue
                backgroundQueryDbModel.RetryCount++;
                return false;
            }

            try
            {
                string LLMMessageResult = messages.First().Content;

                // Replace the ProseGuardian tied to this chat with the new one
                var currentDbModels = await storageService.GetProseGuardiansAsync(s => s.ChatId == backgroundQueryDbModel.ChatId);
                var currentDbModel = currentDbModels?.FirstOrDefault();
                if (currentDbModel == null)
                {
                    // Create a brand new one
                    currentDbModel = new ProseGuardianDbModel
                    {
                        ChatId = backgroundQueryDbModel.ChatId,
                        Content = new ProseGuardianElement
                        {
                            Content = LLMMessageResult,
                        },
                    };

                    await storageService.AddProseGuardianAsync(currentDbModel);
                } else
                {
                    currentDbModel.Content = new ProseGuardianElement
                    {
                        Content = LLMMessageResult,
                    };

                    await storageService.UpdateProseGuardianAsync(currentDbModel);
                }

                var chat = await storageService.GetChatAsync(backgroundQueryDbModel.ChatId);
                if (chat != null)
                {
                    await LLMProviderProcessorQueuer.QueueProcessorsOnAfterPostGeneration(chat);
                }

                backgroundQueryDbModel.EndFocusedGenerationDateTimeUtc = DateTime.UtcNow;
                backgroundQueryDbModel.Status = BackgroundQueryStatus.Completed;
                return true;
            } catch (Exception e)
            {
                LoggingManager.LogToFile("34000b9b-7987-41eb-9608-ab0f9e3bdde8", $"Couldn't complete backgroundTask [{backgroundQueryDbModel.BackgroundQueryId}]. Task will be set to Pending status for re-generation.", e);
                backgroundQueryDbModel.Content = null;
                backgroundQueryDbModel.Status = BackgroundQueryStatus.Pending;
                backgroundQueryDbModel.RetryCount++;
                return false;
            }
        }
    }
}
