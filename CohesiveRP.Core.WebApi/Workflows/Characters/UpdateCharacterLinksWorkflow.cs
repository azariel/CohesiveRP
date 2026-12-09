using CohesiveRP.Common.Exceptions;
using CohesiveRP.Common.WebApi;
using CohesiveRP.Core.Services;
using CohesiveRP.Core.Utils.Characters;
using CohesiveRP.Core.WebApi.RequestDtos.Characters;
using CohesiveRP.Core.WebApi.ResponseDtos.Characters;
using CohesiveRP.Core.WebApi.Workflows.Characters.Abstractions;

namespace CohesiveRP.Core.WebApi.Workflows.Characters;

public class UpdateCharacterLinksWorkflow : IUpdateCharacterLinksWorkflow
{
    private IStorageService storageService;

    public UpdateCharacterLinksWorkflow(IStorageService storageService)
    {
        this.storageService = storageService;
    }

    public async Task<IWebApiResponseDto> UpdateCharacterLinksAsync(string characterId, UpdateCharacterLinksRequestDto requestDto)
    {
        if (requestDto?.CharacterIds == null)
        {
            return new WebApiException
            {
                HttpResultCode = System.Net.HttpStatusCode.BadRequest,
                Message = "The linked character ids are required."
            };
        }

        var characters = await storageService.GetCharactersAsync() ?? [];
        var character = characters.FirstOrDefault(f => f.CharacterId == characterId);

        if (character == null)
        {
            return new WebApiException
            {
                HttpResultCode = System.Net.HttpStatusCode.NotFound,
                Message = $"Character [{characterId}] to link couldn't be found in storage."
            };
        }

        var linkedCharacterIds = CharacterLinksUtils.NormalizeLinkedCharacterIds(character.CharacterId, requestDto.CharacterIds, characters);
        if (!await storageService.SetLinkedCharacterIdsAsync(character.CharacterId, linkedCharacterIds))
        {
            return new WebApiException
            {
                HttpResultCode = System.Net.HttpStatusCode.InternalServerError,
                Message = $"Character [{characterId}] links update failed."
            };
        }

        return new CharacterLinksResponseDto
        {
            HttpResultCode = System.Net.HttpStatusCode.OK,
            LinkedCharacterIds = linkedCharacterIds,
            ParentCharacterIds = CharacterLinksUtils.GetParentCharacterIds(character.CharacterId, characters),
        };
    }
}
