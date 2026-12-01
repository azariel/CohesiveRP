using CohesiveRP.Common.WebApi;
using CohesiveRP.Core.Services;
using CohesiveRP.Core.WebApi.ResponseDtos.CharacterCardRefinements;
using CohesiveRP.Core.WebApi.ResponseDtos.CharacterCardRefinements.BusinessObjects;
using CohesiveRP.Core.WebApi.Workflows.CharacterCardRefinements.Abstractions;

namespace CohesiveRP.Core.WebApi.Workflows.CharacterCardRefinements
{
    public class GetCharacterCardRefinementsWorkflow : IGetCharacterCardRefinementsWorkflow
    {
        private IStorageService storageService;

        public GetCharacterCardRefinementsWorkflow(IStorageService storageService)
        {
            this.storageService = storageService;
        }

        public async Task<IWebApiResponseDto> GetCharacterCardRefinementsAsync(string characterId)
        {
            var queries = await storageService.GetCharacterCardRefinementQueriesAsync(w => w.CharacterId == characterId);

            return new CharacterCardRefinementsResponseDto
            {
                HttpResultCode = System.Net.HttpStatusCode.OK,
                Refinements = (queries ?? []).Select(s => new CharacterCardRefinementResponse
                {
                    CharacterCardRefinementQueryId = s.CharacterCardRefinementQueryId,
                    CharacterId = s.CharacterId,
                    Status = s.Status.ToString(),
                    Tags = s.Tags,
                    Metadata = s.Metadata
                }).ToList()
            };
        }
    }
}
