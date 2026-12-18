using CohesiveRP.Common.Exceptions;
using CohesiveRP.Common.WebApi;
using CohesiveRP.Core.LLMProviderProcessors.Pathfinder.CharactersMutations;
using CohesiveRP.Core.Services;
using CohesiveRP.Core.WebApi.ResponseDtos.Characters.CharacterSheetInstances;
using CohesiveRP.Core.WebApi.Workflows.Characters.Abstractions;
using CohesiveRP.Storage.DataAccessLayer.Pathfinder.CharacterSheetInstances.BusinessObjects;

namespace CohesiveRP.Core.WebApi.Workflows.Characters.CharacterSheets;

public class GetCharacterRelationshipsWorkflow : IGetCharacterRelationshipsWorkflow
{
    private IStorageService storageService;

    public GetCharacterRelationshipsWorkflow(IStorageService storageService)
    {
        this.storageService = storageService;
    }

    public async Task<IWebApiResponseDto> GetCharacterRelationshipsAsync(string chatId, string characterId)
    {
        var characterSheetInstancesTiedToChat = await storageService.GetCharacterSheetsInstanceByChatIdAsync(chatId);
        CharacterSheetInstance owner = characterSheetInstancesTiedToChat?.CharacterSheetInstances?.FirstOrDefault(f => f.CharacterId == characterId);
        if (owner == null)
        {
            return new WebApiException
            {
                HttpResultCode = System.Net.HttpStatusCode.NotFound,
                Message = $"CharacterSheetInstance of characterId {characterId} linked to chatId {chatId} was not found."
            };
        }

        var chat = await storageService.GetChatAsync(chatId);
        var persona = string.IsNullOrWhiteSpace(chat?.PersonaId) ? null : await storageService.GetPersonaByIdAsync(chat.PersonaId);

        var response = new GetCharacterRelationshipsResponseDto
        {
            HttpResultCode = System.Net.HttpStatusCode.OK,
            CharacterSheetInstanceId = owner.CharacterSheetInstanceId,
        };

        foreach (RelationshipMemory memory in (owner.RelationshipMemories ?? new()).Where(w => w != null))
        {
            bool isPersona = !string.IsNullOrWhiteSpace(memory.TargetPersonaId);
            string targetName = isPersona
                ? (memory.TargetPersonaId == chat?.PersonaId ? persona?.Name : null)
                : GetCharacterName(characterSheetInstancesTiedToChat.CharacterSheetInstances.FirstOrDefault(f => f.CharacterId == memory.TargetCharacterId));

            response.Relationships.Add(new CharacterRelationshipResponseItem
            {
                TargetCharacterId = memory.TargetCharacterId,
                TargetPersonaId = memory.TargetPersonaId,
                Version = RelationshipMemoryVersion.Compute(memory),
                TargetName = string.IsNullOrWhiteSpace(targetName) ? "Unknown" : targetName,
                IsPersona = isPersona,
                LatentMood = memory.LatentMood,
                OlderInteractionsSummary = memory.OlderInteractionsSummary,
                RecentInteractions = (memory.RecentInteractions ?? new()).Where(w => w != null).ToList(),
                DefiningMoments = (memory.DefiningMoments ?? new()).Where(w => w != null).OrderByDescending(CharacterRelationshipMerger.GetDefiningMomentScore).ToList(),
            });
        }

        return response;
    }

    private static string GetCharacterName(CharacterSheetInstance instance)
    {
        string firstName = instance?.CharacterSheet?.FirstName?.Trim();
        string lastName = instance?.CharacterSheet?.LastName?.Trim();
        return string.IsNullOrWhiteSpace(lastName) ? firstName : $"{firstName} {lastName}";
    }
}
