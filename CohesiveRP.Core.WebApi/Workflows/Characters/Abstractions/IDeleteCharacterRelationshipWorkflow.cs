using CohesiveRP.Common.WebApi;
using CohesiveRP.Common.Workflows;

namespace CohesiveRP.Core.WebApi.Workflows.Characters.Abstractions
{
    public interface IDeleteCharacterRelationshipWorkflow : IWorkflow
    {
        Task<IWebApiResponseDto> DeleteCharacterRelationshipAsync(string chatId, string characterId, string targetCharacterId, string targetPersonaId);
    }
}
