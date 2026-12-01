using CohesiveRP.Common.WebApi;
using CohesiveRP.Common.Workflows;

namespace CohesiveRP.Core.WebApi.Workflows.CharacterCardRefinements.Abstractions
{
    public interface IGetCharacterCardRefinementsWorkflow : IWorkflow
    {
        Task<IWebApiResponseDto> GetCharacterCardRefinementsAsync(string characterId);
    }
}
