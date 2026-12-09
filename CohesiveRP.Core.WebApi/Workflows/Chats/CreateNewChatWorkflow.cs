using CohesiveRP.Common.Exceptions;
using CohesiveRP.Common.Utils.Parsers;
using CohesiveRP.Common.WebApi;
using CohesiveRP.Core.PromptContext.Utils;
using CohesiveRP.Core.Services;
using CohesiveRP.Core.Utils.Characters;
using CohesiveRP.Core.WebApi.RequestDtos.Chat;
using CohesiveRP.Core.WebApi.ResponseDtos.Chat;
using CohesiveRP.Core.WebApi.Workflows.Chats.Abstractions;
using CohesiveRP.Storage.DataAccessLayer.Chats;
using CohesiveRP.Storage.QueryModels.Chat;
using CohesiveRP.Storage.QueryModels.Message;

namespace CohesiveRP.Core.WebApi.Workflows.Chats
{
    public class CreateNewChatWorkflow : ICreateNewChatWorkflow
    {
        private IStorageService storageService;

        public CreateNewChatWorkflow(IStorageService storageService)
        {
            this.storageService = storageService;
        }

        public async Task<IWebApiResponseDto> AddNewChatAsync(AddNewChatRequestDto requestDto)
        {
            if (string.IsNullOrWhiteSpace(requestDto?.CharacterId))
            {
                return new WebApiException
                {
                    HttpResultCode = System.Net.HttpStatusCode.BadRequest,
                    Message = $"Chat creation failed. The specified characterId was null or empty."
                };
            }

            PersonaDbModel[] personas = await storageService.GetPersonasAsync();
            PersonaDbModel defaultPersona = personas?.FirstOrDefault(w => w.IsDefault);

            if (defaultPersona == null)
            {
                return new WebApiException
                {
                    HttpResultCode = System.Net.HttpStatusCode.BadRequest,
                    Message = $"There is no default Persona in storage. Please select one before creating a new chat."
                };
            }

            string chatName = "New chat";

            List<string> characterIds = [requestDto.CharacterId];
            requestDto.LorebookIds ??= [];
            if (!string.IsNullOrWhiteSpace(requestDto.CharacterId))
            {
                var character = await storageService.GetCharacterByIdAsync(requestDto.CharacterId);

                if (character != null)
                {
                    chatName = character.Name;

                    // The chat starts with the main character, its linked characters and theirs, and uses the lorebooks of all of them
                    var allCharacters = await storageService.GetCharactersAsync() ?? [];
                    characterIds = CharacterLinksUtils.ExpandLinkedCharacterIds(requestDto.CharacterId, allCharacters);

                    foreach (string characterIdInChat in characterIds)
                    {
                        var characterInChat = allCharacters.FirstOrDefault(f => f.CharacterId == characterIdInChat);
                        if (characterInChat?.InherentLorebookIds != null && characterInChat.InherentLorebookIds.Count > 0)
                            requestDto.LorebookIds.AddRange(characterInChat.InherentLorebookIds);
                    }

                    requestDto.LorebookIds = [.. requestDto.LorebookIds.Distinct()];
                }
            }

            CreateChatQueryModel queryModel = new()
            {
                Name = chatName,
                SelectedChatCompletionPresets = null,
                PersonaId = defaultPersona.PersonaId,
                CharacterIds = characterIds,
                LorebookIds = requestDto.LorebookIds,
            };

            ChatDbModel newlyCreatedChat = await storageService.AddChatAsync(queryModel);

            if (newlyCreatedChat == null)
            {
                return new WebApiException
                {
                    HttpResultCode = System.Net.HttpStatusCode.InternalServerError,
                    Message = $"Chat creation failed in storage."
                };
            }

            // Add the chat default Avatar (same as the character's)
            if (newlyCreatedChat.CharacterIds != null && newlyCreatedChat.CharacterIds.Count > 0)
            {
                var characterDbModel = await storageService.GetCharacterByIdAsync(newlyCreatedChat.CharacterIds.First().ToLowerInvariant());
                string characterAvatarFilePath = Path.Combine(WebConstants.CharactersAvatarFilePath, characterDbModel.Name, WebConstants.AvatarFileName);
                if (File.Exists(characterAvatarFilePath))
                {
                    string chatDirectoryPath = Path.Combine(WebConstants.ChatsAvatarFilePath, newlyCreatedChat.ChatId);
                    if (!Directory.Exists(chatDirectoryPath))
                    {
                        Directory.CreateDirectory(chatDirectoryPath);
                    }

                    File.Copy(characterAvatarFilePath, Path.Combine(chatDirectoryPath, WebConstants.AvatarFileName));
                }
            }

            // Add first message from AI
            List<CharacterDbModel> tiedCharacters = await AddFirstChatMessage(newlyCreatedChat);

            // Update characters lastActivity field
            if (newlyCreatedChat.CharacterIds != null)
            {
                foreach (string characterId in newlyCreatedChat.CharacterIds)
                {
                    try
                    {
                        var characterToUpdate = await storageService.GetCharacterByIdAsync(characterId);
                        characterToUpdate.LastActivityAtUtc = DateTime.UtcNow;
                        await storageService.UpdateCharacterAsync(characterToUpdate);
                    } catch (Exception) { } // nothing, just skip
                }
            }

            return new ChatCreationResponseDto
            {
                ChatId = newlyCreatedChat.ChatId,
                ChatName = newlyCreatedChat.Name,
                AvatarFilePath = newlyCreatedChat.AvatarFilePath,
                HttpResultCode = System.Net.HttpStatusCode.OK,
            };
        }

        private async Task<List<CharacterDbModel>> AddFirstChatMessage(ChatDbModel newlyCreatedChat)
        {
            List<CharacterDbModel> tiedCharacters = new();
            if (newlyCreatedChat.CharacterIds != null && newlyCreatedChat.CharacterIds.Count > 0)
            {
                if (newlyCreatedChat.CharacterIds.Count == 1)
                {
                    var character = await storageService.GetCharacterByIdAsync(newlyCreatedChat.CharacterIds[0]);

                    if (character != null)
                        tiedCharacters.Add(character);

                    await AddFirstChatMessageStandardChat(newlyCreatedChat.ChatId, character);
                } else
                {
                    // In the order of the chat: its first character is the main one
                    var allCharacters = await storageService.GetCharactersAsync() ?? [];
                    var characters = newlyCreatedChat.CharacterIds
                        .Select(characterId => allCharacters.FirstOrDefault(f => f.CharacterId == characterId))
                        .Where(w => w != null)
                        .ToArray();

                    if (characters.Length > 0)
                        tiedCharacters.AddRange(characters);

                    await AddFirstChatMessageGroupChat(newlyCreatedChat.ChatId, characters);
                }
            }

            return tiedCharacters;
        }

        private async Task AddFirstChatMessageGroupChat(string chatId, CharacterDbModel[] characters)
        {
            // TODO
            await AddFirstChatMessageStandardChat(chatId, characters.FirstOrDefault());
        }

        private async Task AddFirstChatMessageStandardChat(string chatId, CharacterDbModel character)
        {
            // Get the user's name and character's name
            var chat = await storageService.GetChatAsync(chatId);
            var characterSheetInstancesTiedToChat = await storageService.GetCharacterSheetsInstanceByChatIdAsync(chat.ChatId);
            var personaLinkedToChat = await storageService.GetPersonaByIdAsync(chat.PersonaId);
            var personaCharacterSheetBlueprints = await storageService.GetCharacterSheetsByFuncAsync(f => f.PersonaId == chat.PersonaId);
            var personaName = CharacterUtils.GetFullPersonaNameFromContext(chat.PersonaId, personaLinkedToChat, characterSheetInstancesTiedToChat, personaCharacterSheetBlueprints.FirstOrDefault());

            var mainCharacterIdInChat = chat.CharacterIds.FirstOrDefault();
            var mainCharacterLinkedToChat = await storageService.GetCharacterByIdAsync(mainCharacterIdInChat);
            var mainCharacterSheetBlueprints = await storageService.GetCharacterSheetsByFuncAsync(f => f.CharacterId == mainCharacterIdInChat);
            var characterName = CharacterUtils.GetFullCharacterNameFromContext(mainCharacterIdInChat, mainCharacterLinkedToChat, characterSheetInstancesTiedToChat, mainCharacterSheetBlueprints.FirstOrDefault());

            var queryModel = new CreateMessageQueryModel
            {
                ChatId = chatId,
                CreatedAtUtc = DateTime.UtcNow,
                SourceType = Common.BusinessObjects.MessageSourceType.AI,
                Summarized = false,
                InRoleplayDateTime = null,// At this point, we just generated the message, we don't know the inRoleplay datetime yet, we need the input of the sceneTracker for that
                MessageContent = ChatMessageParserUtils.ParseMessage(character.FirstMessage).InjectMacros(personaName, characterName),
                ThinkingContent = "",
                CharacterId = character.CharacterId,
                CharacterAvatars = null,
            };
            await storageService.AddMessageAsync(queryModel);
        }
    }
}
