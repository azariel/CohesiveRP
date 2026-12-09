using CohesiveRP.Common.WebApi;
using CohesiveRP.Common.Workflows;

namespace CohesiveRP.Core.WebApi.Workflows.Characters.Abstractions
{
    public interface IGetCharacterLinksWorkflow : IWorkflow
    {
        Task<IWebApiResponseDto> GetCharacterLinksAsync(string characterId);
    }
}
