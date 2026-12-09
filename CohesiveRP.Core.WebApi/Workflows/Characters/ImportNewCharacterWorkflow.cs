using CohesiveRP.Common.Exceptions;
using CohesiveRP.Common.Utils;
using CohesiveRP.Common.WebApi;
using CohesiveRP.Core.CharacterCards;
using CohesiveRP.Core.CharacterCards.Loaders;
using CohesiveRP.Core.CharacterCards.Loaders.CCv3.BusinessObjects;
using CohesiveRP.Core.CharacterCards.Loaders.Chara.BusinessObjects;
using CohesiveRP.Core.CharacterCards.Loaders.CohesiveRPv1.BusinessObjects;
using CohesiveRP.Core.DtoConverters.Abstractions;
using CohesiveRP.Core.Services;
using CohesiveRP.Core.Utils.Characters;
using CohesiveRP.Core.WebApi.RequestDtos.Characters;
using CohesiveRP.Core.WebApi.ResponseDtos.Characters;
using CohesiveRP.Core.WebApi.Workflows.Characters.Abstractions;
using CohesiveRP.Storage.DataAccessLayer.BackgroundQueries.BusinessObjects;
using CohesiveRP.Core.LLMProviderProcessors.CharacterRefinement;
using CohesiveRP.Storage.DataAccessLayer.CharacterCardsRefinements;
using CohesiveRP.Storage.DataAccessLayer.CharacterCardsRefinements.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.Chats;
using CohesiveRP.Storage.QueryModels.BackgroundQuery;
using CohesiveRP.Storage.QueryModels.Chat;
using SixLabors.ImageSharp;

namespace CohesiveRP.Core.WebApi.Workflows.Chat;

public class ImportNewCharacterWorkflow : IImportNewCharacterWorkflow
{
    private IStorageService storageService;
    private ILorebookDtoConverter lorebookDtoConverter;

    public ImportNewCharacterWorkflow(IStorageService storageService, ILorebookDtoConverter lorebookDtoConverter)
    {
        this.storageService = storageService;
        this.lorebookDtoConverter = lorebookDtoConverter;
    }

    public async Task<IWebApiResponseDto> ImportNewCharacterAsync(ImportNewCharacterRequestDto requestDto)
    {
        requestDto = requestDto ?? throw new ArgumentNullException(nameof(requestDto));
        ArgumentNullException.ThrowIfNull(requestDto.File);

        using Stream stream = requestDto.File.OpenReadStream();
        using Image image = await Image.LoadAsync(stream);
        ICharacterCard characterCard = CharacterCardLoader.LoadCharacterCard(image);

        if (characterCard == null)
        {
            return new WebApiException
            {
                HttpResultCode = System.Net.HttpStatusCode.BadRequest,
                Message = $"File to import did not contain a valid format embedding a character card."
            };
        }

        var characterCardCCv3 = characterCard as CCv3CharacterCard;
        var characterCardCharaJanitorAI = characterCard as CharaCharacterCard;
        var characterCardCRPv1 = characterCard as CohesiveRPv1CharacterCard;
        if (characterCardCCv3 == null && characterCardCRPv1 == null && characterCardCharaJanitorAI == null)
        {
            return new WebApiException
            {
                HttpResultCode = System.Net.HttpStatusCode.InternalServerError,
                Message = $"Unsupported format. Character card was found, but format is unsupported at the moment."
            };
        }

        // Validate that the character doesn't already exists
        string characterName = characterCardCRPv1?.Data?.Character?.Name ?? characterCardCCv3?.Data?.Name ?? characterCardCharaJanitorAI?.Name ?? "[Unknown]";
        var allCharacters = await storageService.GetCharactersAsync();
        if (allCharacters.Any(a => a.Name == characterName))
        {
            if (characterCardCRPv1?.Data?.Character?.Name != null)
            {
                characterCardCRPv1.Data.Character.Name = $"{characterCardCRPv1.Data.Character.Name}_{Guid.NewGuid().ToString()}";
            } else if (characterCardCCv3?.Data?.Name != null)
            {
                characterCardCCv3.Data.Name = $"{characterCardCCv3.Data.Name}_{Guid.NewGuid().ToString()}";
            } else if (characterCardCharaJanitorAI?.Name != null)
            {
                characterCardCharaJanitorAI.Name = $"{characterCardCharaJanitorAI.Name}_{Guid.NewGuid().ToString()}";
            } else
            {
                return new WebApiException
                {
                    HttpResultCode = System.Net.HttpStatusCode.InternalServerError,
                    Message = $"Unsupported format. Character card was found, but format is unsupported at the moment."
                };
            }

            //return new WebApiException
            //{
            //    HttpResultCode = System.Net.HttpStatusCode.BadRequest,
            //    Message = $"Found character with name [{characterName}], but this character is already present in storage. Please remove that character before re-importing it."
            //};
        }

        // Add the character
        AddCharacterQueryModel queryModel = null;

        if (characterCardCRPv1?.Data?.Character != null)
        {
            queryModel = new()
            {
                Name = FileUtils.SanitizeNameForWindowsPath(characterCardCRPv1.Data.Character.Name.Trim()),
                Creator = characterCardCRPv1.Data.Character.Creator,
                CreatorNotes = characterCardCRPv1.Data.Character.CreatorNotes,
                Description = characterCardCRPv1.Data.Character.Description,
                IncludeDescriptionInPrompt = true,
                Tags = characterCardCRPv1.Data.Character.Tags,
                FirstMessage = characterCardCRPv1.Data.Character.FirstMessage,
                AlternateGreetings = characterCardCRPv1.Data.Character.AlternateGreetings,
                ImageGenerationConfiguration = characterCardCRPv1.Data.Character.ImageGenerationConfiguration,
                Scenario = characterCardCRPv1.Data.Character.Scenario,
                Personality = characterCardCRPv1.Data.Character.Personality,
            };

        } else if (characterCardCCv3?.Data != null)
        {
            queryModel = new()
            {
                Name = FileUtils.SanitizeNameForWindowsPath(characterCardCCv3.Data.Name.Trim()),
                Creator = characterCardCCv3.Data.Creator,
                CreatorNotes = characterCardCCv3.Data.CreatorNotes,
                Description = characterCardCCv3.Data.Description,
                IncludeDescriptionInPrompt = true,
                Tags = characterCardCCv3.Data.Tags,
                FirstMessage = characterCardCCv3.Data.FirstMessage,
                AlternateGreetings = characterCardCCv3.Data.AlternateGreetings,
                ImageGenerationConfiguration = new(),
                Personality = characterCardCCv3.Data.Personality,
                Scenario = characterCardCCv3.Data.Scenario,
            };

        } else if (characterCardCharaJanitorAI != null)
        {
            var charName = FileUtils.SanitizeNameForWindowsPath(characterCardCharaJanitorAI.Name.Trim());

            queryModel = new()
            {
                Name = charName,
                Creator = "",
                CreatorNotes = "",
                Description = characterCardCharaJanitorAI.Description,
                IncludeDescriptionInPrompt = true,
                Tags = [],
                FirstMessage = characterCardCharaJanitorAI.FirstMessage,
                AlternateGreetings = null,
                ImageGenerationConfiguration = new(),
                Personality = characterCardCharaJanitorAI.Personality,
                Scenario = characterCardCharaJanitorAI.Scenario,
            };
        }

        CharacterDbModel importCharacterResult = await storageService.AddCharacterAsync(queryModel);
        if (importCharacterResult == null)
        {
            return new WebApiException
            {
                HttpResultCode = System.Net.HttpStatusCode.InternalServerError,
                Message = $"Couldn't import character. Check server logs for mor information."
            };
        }

        // Save the characterSheet if available
        if (characterCardCRPv1?.Data?.CharacterSheet != null)
        {
            var existingCharacterSheet = await storageService.GetCharacterSheetByCharacterIdAsync(importCharacterResult.CharacterId);

            if (existingCharacterSheet == null)
            {
                // Create a new characterSheet
                var newCharacterSheet = new CharacterSheetDbModel
                {
                    CharacterSheet = characterCardCRPv1.Data.CharacterSheet,
                    CharacterId = importCharacterResult.CharacterId,
                };

                await storageService.AddCharacterSheetAsync(newCharacterSheet);
            } else
            {
                // Update an existing characterSheet
                existingCharacterSheet.CharacterSheet = characterCardCRPv1.Data.CharacterSheet;
                await storageService.UpdateCharacterSheetAsync(existingCharacterSheet);
            }
        }

        CharacterUtils.CreateCharacterAssets(importCharacterResult.Name);

        // Save the image (avatar) on disk
        string directoryCharacter = Path.Combine(WebConstants.CharactersAvatarFilePath, importCharacterResult.Name.ToLowerInvariant().Trim());
        if (!Directory.Exists(directoryCharacter))
        {
            Directory.CreateDirectory(directoryCharacter);
        }

        image?.Save(Path.Combine(directoryCharacter, WebConstants.AvatarFileName));

        // handle the embedded lorebook if any
        if (characterCardCCv3?.Data?.CharacterBook != null)
        {
            LorebookDbModel lorebookDbModel = lorebookDtoConverter.Convert(characterCardCCv3.Data.CharacterBook);
            lorebookDbModel.OwnerCharacterId = importCharacterResult.CharacterId;// Owned by the character: deleted with it
            LorebookDbModel resultLoreBook = await storageService.AddLorebookAsync(lorebookDbModel);

            // Link that lorebook to the character inherent lorebooks (the lorebooks that will be tethered to this character automatically upon new chat)
            importCharacterResult.InherentLorebookIds ??= new List<string>();
            if (!importCharacterResult.InherentLorebookIds.Contains(resultLoreBook.LorebookId))
            {
                importCharacterResult.InherentLorebookIds.Add(resultLoreBook.LorebookId);
                await storageService.UpdateCharacterAsync(importCharacterResult);
            }

            if (resultLoreBook != null)
            {
                try
                {
                    // save the image as the default lorebook avatar on disk
                    string directorylorebook = Path.Combine(WebConstants.LorebooksAvatarFilePath, resultLoreBook.LorebookId);
                    if (!Directory.Exists(directorylorebook))
                    {
                        Directory.CreateDirectory(directorylorebook);
                    }

                    image?.Save(Path.Combine(directorylorebook, WebConstants.AvatarFileName));
                } catch (Exception)
                {
                    // ignore
                }
            }
        }

        // Post-import background queries to enhance and standardize the imported character
        // This could lead to a cleanup of the description to split the initial scenario/backstory, the actual character, the requirements to the LLM, etc. May also clean up the first message (asterisks are for thoughts in cohesiveRP, etc). Once that's cleaned up, if the characterCard represents a single character (and not a narrator), it may generate a characterSheet automatically, possibly also the initial illustrations for this character, etc.
        await QueueCharacterCardRefinerBackgroundTasks(importCharacterResult);

        // Convert DbModel to an acceptable web model (without sensitive information)
        var responseDto = new CharacterResponseDto
        {
            HttpResultCode = System.Net.HttpStatusCode.OK,
            Character = new()
            {
                CharacterId = importCharacterResult.CharacterId,
                Name = importCharacterResult.Name,
                Creator = importCharacterResult.Creator,
                CreatorNotes = importCharacterResult.CreatorNotes,
                Description = importCharacterResult.Description,
                IncludeDescriptionInPrompt = importCharacterResult.IncludeDescriptionInPrompt,
                Tags = importCharacterResult.Tags,
                FirstMessage = importCharacterResult.FirstMessage,
                AlternateGreetings = importCharacterResult.AlternateGreetings,
                LastActivityAtUtc = importCharacterResult.LastActivityAtUtc,
                CreatedAtUtc = importCharacterResult.CreatedAtUtc,
                ImageGenerationConfiguration = importCharacterResult.ImageGenerationConfiguration,
                Scenario = importCharacterResult.Scenario,
                Personality = importCharacterResult.Personality,
            }
        };

        return responseDto;
    }

    private async Task QueueCharacterCardRefinerBackgroundTasks(CharacterDbModel characterToRefine)
    {
        if(characterToRefine == null)
        {
            // nothing to refine
            return;
        }

        var settings = await storageService.GetGlobalSettingsAsync();
        if(!settings.FeaturesSettings.EnableCharacterCardRefinements)
        {
            return;
        }

        // We want to queue a refining task for the character's description, but also for the scenario field, for a character sheet and for every single greetings. We also want to keep the original fields in storage for reference.

        // Start by refining the Scenario to keep only the scenario around that character, nothing else, no LLM instructions, etc.
        await storageService.AddCharacterCardRefinementQueryAsync(
            new CharacterCardRefinementDbModel()
            {
                CharacterId = characterToRefine.CharacterId,
                DependenciesTags = [],
                Tags = [CharacterCardRefinementTaskTag.Scenario.ToString()],
            }
        );

        // Then, we want to refine the character description. It should contains only the description.
        await storageService.AddCharacterCardRefinementQueryAsync(
            new CharacterCardRefinementDbModel()
            {
                CharacterId = characterToRefine.CharacterId,
                DependenciesTags = [CharacterCardRefinementTaskTag.Scenario.ToString()],
                Tags = [CharacterCardRefinementTaskTag.Description.ToString()],
            }
        );

        // Then, we want to refine the character personality. It should contains only a few key points around the personality.
        await storageService.AddCharacterCardRefinementQueryAsync(
            new CharacterCardRefinementDbModel()
            {
                CharacterId = characterToRefine.CharacterId,
                DependenciesTags = [CharacterCardRefinementTaskTag.Description.ToString()],
                Tags = [CharacterCardRefinementTaskTag.Personality.ToString()],
                Metadata = string.IsNullOrWhiteSpace(characterToRefine.Scenario) ? CharacterCardRefinementFields.SCENARIO_INFERRED_METADATA : null,
            }
        );

        // Then, we want to refine the concise description, which is what is always injected to the LLM so that it knows when to play that character
        await storageService.AddCharacterCardRefinementQueryAsync(
            new CharacterCardRefinementDbModel()
            {
                CharacterId = characterToRefine.CharacterId,
                DependenciesTags = [CharacterCardRefinementTaskTag.Personality.ToString()],
                Tags = [CharacterCardRefinementTaskTag.ConciseDescription.ToString()],
            }
        );

        // Then, the first message, which is the main 'greeting'
        await storageService.AddCharacterCardRefinementQueryAsync(
            new CharacterCardRefinementDbModel()
            {
                CharacterId = characterToRefine.CharacterId,
                DependenciesTags = [CharacterCardRefinementTaskTag.ConciseDescription.ToString()],
                Tags = [CharacterCardRefinementTaskTag.FirstMessage.ToString()],
            }
        );

        // Also refine the alternate greetings
        if(characterToRefine.AlternateGreetings != null)
        {
            for (int i = 0; i < characterToRefine.AlternateGreetings.Count; i++)
            {
                string greeting = characterToRefine.AlternateGreetings[i];
                if (string.IsNullOrWhiteSpace(greeting))
                    continue;

                await storageService.AddCharacterCardRefinementQueryAsync(
                    new CharacterCardRefinementDbModel()
                    {
                        CharacterId = characterToRefine.CharacterId,
                        DependenciesTags = [CharacterCardRefinementTaskTag.FirstMessage.ToString()],
                        Tags = [CharacterCardRefinementTaskTag.Greeting.ToString()],
                        Metadata = $"{i}",
                    }
                );
            }
        }
    }
}
