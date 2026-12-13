using CohesiveRP.Common.WebApi;
using CohesiveRP.Common.Workflows;

namespace CohesiveRP.Core.WebApi.Workflows.Characters.Abstractions
{
    public interface IGetCharacterRelationshipsWorkflow : IWorkflow
    {
        Task<IWebApiResponseDto> GetCharacterRelationshipsAsync(string chatId, string characterId);
    }
}
