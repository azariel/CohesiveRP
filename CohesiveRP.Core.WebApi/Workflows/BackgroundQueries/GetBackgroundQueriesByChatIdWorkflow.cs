using CohesiveRP.Common.WebApi;
using CohesiveRP.Core.Services;
using CohesiveRP.Core.Services.Progress;
using CohesiveRP.Core.WebApi.ResponseDtos.BackgroundQueries;
using CohesiveRP.Core.WebApi.ResponseDtos.BackgroundQueries.BusinessObjects;
using CohesiveRP.Core.WebApi.Workflows.Settings.Abstractions;
using CohesiveRP.Storage.DataAccessLayer.AIQueries;

namespace CohesiveRP.Core.WebApi.Workflows.Chat;

public class GetBackgroundQueriesByChatIdWorkflow : IGetBackgroundQueriesByChatIdWorkflow
{
    private IStorageService storageService;

    private ILLMQueryProgressTracker progressTracker;

    public GetBackgroundQueriesByChatIdWorkflow(IStorageService storageService, ILLMQueryProgressTracker progressTracker)
    {
        this.storageService = storageService;
        this.progressTracker = progressTracker;
    }

    public async Task<IWebApiResponseDto> GetBackgroundQueries(string chatId)
    {
        BackgroundQueryDbModel[] backgroundQueries = await storageService.GetBackgroundQueriesByChatIdAsync(chatId) ?? [];

        var responseDto = new BackgroundQueriesResponseDto
        {
            HttpResultCode = System.Net.HttpStatusCode.OK,
            ChatId = chatId,
            Queries = backgroundQueries.Select(s => new BackgroundQueryModel
            {
                LinkedId = s.LinkedId,
                BackgroundQueryId = s.BackgroundQueryId,
                CreatedAtUtc = s.CreatedAtUtc,
                AgeMs = s.CreatedAtUtc == null ? 0 : (long)Math.Max(0, (DateTime.UtcNow - s.CreatedAtUtc.Value).TotalMilliseconds),
                StartFocusedGenerationDateTimeUtc = s.StartFocusedGenerationDateTimeUtc,
                EndFocusedGenerationDateTimeUtc = s.EndFocusedGenerationDateTimeUtc,
                Tags = s.Tags,
                DependenciesTags = s.DependenciesTags,
                Status = s.Status,
                Priority = s.Priority,
                Content = s.Content,
                Progress = progressTracker.Get(s.BackgroundQueryId),
            }).ToArray(),
        };

        return responseDto;
    }
}
