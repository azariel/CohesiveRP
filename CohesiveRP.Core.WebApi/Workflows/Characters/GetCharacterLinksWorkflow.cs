using CohesiveRP.Common.Exceptions;
using CohesiveRP.Common.WebApi;
using CohesiveRP.Core.Services;
using CohesiveRP.Core.Utils.Characters;
using CohesiveRP.Core.WebApi.ResponseDtos.Characters;
using CohesiveRP.Core.WebApi.Workflows.Characters.Abstractions;

namespace CohesiveRP.Core.WebApi.Workflows.Characters;

public class GetCharacterLinksWorkflow : IGetCharacterLinksWorkflow
{
    private IStorageService storageService;

    public GetCharacterLinksWorkflow(IStorageService storageService)
    {
        this.storageService = storageService;
    }

    public async Task<IWebApiResponseDto> GetCharacterLinksAsync(string characterId)
    {
        var characters = await storageService.GetCharactersAsync() ?? [];
        var character = characters.FirstOrDefault(f => f.CharacterId == characterId);

        if (character == null)
        {
            return new WebApiException
            {
                HttpResultCode = System.Net.HttpStatusCode.NotFound,
                Message = $"Character with id {characterId} was not found."
            };
        }

        return new CharacterLinksResponseDto
        {
            HttpResultCode = System.Net.HttpStatusCode.OK,
            LinkedCharacterIds = CharacterLinksUtils.NormalizeLinkedCharacterIds(character.CharacterId, character.LinkedCharacterIds, characters),
            ParentCharacterIds = CharacterLinksUtils.GetParentCharacterIds(character.CharacterId, characters),
        };
    }
}
