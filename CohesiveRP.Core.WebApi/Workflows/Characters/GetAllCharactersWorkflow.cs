using CohesiveRP.Common.WebApi;
using CohesiveRP.Core.CharacterCards.Loaders.CohesiveRPv1.BusinessObjects;
using CohesiveRP.Core.Services;
using CohesiveRP.Core.Utils.Characters;
using CohesiveRP.Core.WebApi.ResponseDtos.Characters;
using CohesiveRP.Core.WebApi.ResponseDtos.Characters.BusinessObjects;
using CohesiveRP.Core.WebApi.Workflows.Characters.Abstractions;
using CohesiveRP.Storage.DataAccessLayer.Characters.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.Chats;
using CohesiveRP.Storage.DataAccessLayer.SceneTracker.BusinessObjects;

namespace CohesiveRP.Core.WebApi.Workflows.Chat;

public class GetAllCharactersWorkflow : IGetAllCharactersWorkflow
{
    private IStorageService storageService;

    public GetAllCharactersWorkflow(IStorageService storageService)
    {
        this.storageService = storageService;
    }

    public async Task<IWebApiResponseDto> GetAllCharactersAsync()
    {
        CharacterDbModel[] characters = await storageService.GetCharactersAsync();

        if (characters == null || characters.Length <= 0)
        {
            return new CharactersResponseDto
            {
                HttpResultCode = System.Net.HttpStatusCode.OK,
                Characters = new List<CharacterResponse>()
            };
        }

        // Computed over every character, not only the ones returned below
        HashSet<string> idsWithParent = CharacterLinksUtils.GetCharacterIdsWithParent(characters);

        // Convert DbModel to an acceptable web model (without sensitive information)
        var responseDto = new CharactersResponseDto
        {
            HttpResultCode = System.Net.HttpStatusCode.OK,
            // TODO: pagination instead of take(512)
            Characters = characters.Take(512).Select(s => new CharacterResponse
            {
                CharacterId = s.CharacterId,
                Name = s.Name,
                CreatedAtUtc = s.CreatedAtUtc,
                Creator = s.Creator,
                CreatorNotes = s.CreatorNotes,
                Description = s.Description,
                IncludeDescriptionInPrompt = s.IncludeDescriptionInPrompt,
                Tags = s.Tags,
                ConciseDescription = s.ConciseDescription,
                Scenario = s.Scenario,
                Personality = s.Personality,
                FirstMessage = s.FirstMessage,
                AlternateGreetings = s.AlternateGreetings,
                LastActivityAtUtc = s.LastActivityAtUtc,
                HasLinkedParent = idsWithParent.Contains(s.CharacterId),
                ImageGenerationConfiguration = new CharacterImageGenerationConfiguration()
                {
                    IllustratorTag = s.ImageGenerationConfiguration?.IllustratorTag,
                    IllustrationMapOutfits = s.ImageGenerationConfiguration?.IllustrationMapOutfits?.Select(imo => new IllustrationMapOutfit
                    {
                        IllustratorPromptInjection = imo?.IllustratorPromptInjection,
                        Outfit = imo?.Outfit ?? ClothingStateOfDress.Clothed,
                        SourceAvatars = CharacterAvatarsUtils.GetCharacterSourceAvatars(s, imo?.Outfit ?? ClothingStateOfDress.Clothed),
                        ExpressionAvatars = CharacterAvatarsUtils.GetCharacterExpressionAvatars(s, imo?.Outfit ?? ClothingStateOfDress.Clothed),
                    }).ToList()
                },
            }).OrderByDescending(o => o.LastActivityAtUtc).ToList()
        };

        return responseDto;
    }
}
