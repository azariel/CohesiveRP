using CohesiveRP.Common.WebApi;
using CohesiveRP.Common.Workflows;
using CohesiveRP.Core.WebApi.RequestDtos.Characters.CharacterSheetInstances;

namespace CohesiveRP.Core.WebApi.Workflows.Characters.Abstractions
{
    public interface IUpdateCharacterRelationshipWorkflow : IWorkflow
    {
        Task<IWebApiResponseDto> UpdateCharacterRelationshipAsync(UpdateCharacterRelationshipRequestDto requestDto);
    }
}
