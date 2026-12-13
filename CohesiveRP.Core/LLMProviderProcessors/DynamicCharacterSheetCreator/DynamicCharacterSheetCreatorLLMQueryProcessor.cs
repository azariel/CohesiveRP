using CohesiveRP.Common.Diagnostics;
using CohesiveRP.Common.Serialization;
using CohesiveRP.Common.Utils.Parsers;
using CohesiveRP.Core.LLMProviderManager;
using CohesiveRP.Core.LLMProviderProcessors.DynamicCharacterCreator.BusinessObjects;
using CohesiveRP.Core.PromptContext.Abstractions;
using CohesiveRP.Core.PromptContext.Builders;
using CohesiveRP.Core.PromptContext.Builders.Directive;
using CohesiveRP.Core.Services;
using CohesiveRP.Core.Services.LLMApiProvider;
using CohesiveRP.Core.Services.Summary;
using CohesiveRP.Storage.DataAccessLayer.AIQueries;
using CohesiveRP.Storage.DataAccessLayer.BackgroundQueries.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.Chats;
using CohesiveRP.Core.LLMProviderProcessors.Pathfinder.CharactersMutations;
using CohesiveRP.Storage.DataAccessLayer.Pathfinder.CharacterSheetInstances.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.Pathfinder.ChatCharactersRolls.BusinessObjects;
using CohesiveRP.Storage.QueryModels.BackgroundQuery;
using CohesiveRP.Storage.QueryModels.Chat;

namespace CohesiveRP.Core.LLMProviderProcessors.DynamicCharacterCreator
{
    internal class DynamicCharacterSheetCreatorLLMQueryProcessor : LLMQueryProcessor
    {
        public DynamicCharacterSheetCreatorLLMQueryProcessor(
            ChatCompletionPresetType completionPresetType,
            BackgroundQuerySystemTags tag,
            BackgroundQueryDbModel backgroundQueryDbModel,
            IPromptContextBuilderFactory contextBuilderFactory,
            IPromptContextElementBuilderFactory promptContextElementBuilderFactory,
            IStorageService storageService,
            IHttpLLMApiProviderService httpLLMApiProviderService,
            ISummaryService summaryService) : base(
                completionPresetType,
                tag,
                backgroundQueryDbModel,
                contextBuilderFactory,
                promptContextElementBuilderFactory,
                storageService,
                httpLLMApiProviderService,
                summaryService)
        { }

        public override async Task<bool> ProcessCompletedQueryAsync()
        {
            if (!await base.ProcessCompletedQueryAsync())
            {
                backgroundQueryDbModel.Content = null;
                backgroundQueryDbModel.Status = BackgroundQueryStatus.Pending;// re-queue
                backgroundQueryDbModel.RetryCount++;
                return false;
            }

            // Deserialize the generic content into a valid CharacterSheet
            try
            {
                LLMApiResponseMessage LLMmessage = messages.LastOrDefault();
                IShareableContextLink shareableContextLink = promptContext.ShareableContextLinks.FirstOrDefault(f => f.LinkedBuilder is PromptContextCharacterSheetCreationBuilder);
                if (shareableContextLink == null)
                {
                    LoggingManager.LogToFile("dc9830ad-b6df-4c15-b735-e0f9b74dfe72", $"No ShareableContextLink of type [{nameof(PromptContextCharacterSheetCreationBuilder)}] found.");
                    return false;
                }

                string characterSheetJson = LLMResponseParser.ParseOnlyJson(messages.First().Content);
                CharacterSheet characterSheetFromLLMApiResponse = JsonCommonSerializer.DeserializeFromString<CharacterSheet>(characterSheetJson);

                if (string.IsNullOrWhiteSpace(characterSheetFromLLMApiResponse?.FirstName) ||
                    characterSheetFromLLMApiResponse.FirstName.ToLowerInvariant().Trim() == "unknown")
                {
                    backgroundQueryDbModel.Content = null;
                    backgroundQueryDbModel.Status = BackgroundQueryStatus.Pending;// re-queue
                    backgroundQueryDbModel.RetryCount++;
                    return false;
                }

                // Add a new CharacterSheet in storage for this character
                var links = JsonCommonSerializer.DeserializeFromString<ShareableNewCharacterLinks>(backgroundQueryDbModel.LinkedId);
                if (links?.CharacterId == null || links.InteractiveUserInputQueryId == null)
                {
                    // There's no fix for this
                    backgroundQueryDbModel.Status = BackgroundQueryStatus.Error;
                    return false;
                }

                CharacterSheetDbModel dbModelCharacterSheet = new()
                {
                    CharacterId = links.CharacterId,
                    CharacterSheet = characterSheetFromLLMApiResponse,
                };

                var characterSheetDbModel = await storageService.AddCharacterSheetAsync(dbModelCharacterSheet);
                if (characterSheetDbModel == null)
                {
                    LoggingManager.LogToFile("0096f909-23ce-4496-af6f-6d4fffba9d1a", $"Couldn't complete backgroundTask [{backgroundQueryDbModel.BackgroundQueryId}] of Type [{tag}]. Couldn't create new characterSheet in storage.");
                    backgroundQueryDbModel.Content = null;
                    backgroundQueryDbModel.Status = BackgroundQueryStatus.Pending;
                    backgroundQueryDbModel.RetryCount++;
                    return false;
                }

                // Add a characterSheetInstance to the ChatId as well, reading and writing the row inside the chat's lock so a concurrent writer cannot be overwritten
                bool hasInstancesRow = false;
                bool isUpdated = await storageService.MutateCharacterSheetInstancesAsync(backgroundQueryDbModel.ChatId, currentCharacterSheetsInstancesInChat =>
                {
                    hasInstancesRow = true;

                    currentCharacterSheetsInstancesInChat.CharacterSheetInstances ??= new();

                    // Remove any characterSheet matching the name of the character we're adding if they don't link to a valid blueprint
                    string newCharacterName = $"{characterSheetFromLLMApiResponse.FirstName} {characterSheetFromLLMApiResponse.LastName}".Trim();
                    var characterSheetsToRemove = currentCharacterSheetsInstancesInChat.CharacterSheetInstances.Where(w =>
                        w.CharacterSheetId == null && (
                            newCharacterName.Equals(w.CharacterSheet.FirstName, StringComparison.InvariantCultureIgnoreCase) ||
                            newCharacterName.Equals(w.CharacterSheet.LastName, StringComparison.InvariantCultureIgnoreCase) ||
                            newCharacterName.Equals($"{w.CharacterSheet.FirstName.ToLowerInvariant()} {w.CharacterSheet.LastName?.ToLowerInvariant()}", StringComparison.InvariantCultureIgnoreCase)
                        )).ToList();

                    foreach (var characterSheetInstanceToRemove in characterSheetsToRemove)
                    {
                        currentCharacterSheetsInstancesInChat.CharacterSheetInstances.Remove(characterSheetInstanceToRemove);
                    }

                    if(string.IsNullOrWhiteSpace(characterSheetFromLLMApiResponse.PenisSize) && 
                       !string.IsNullOrWhiteSpace(characterSheetFromLLMApiResponse.Gender) &&
                       characterSheetFromLLMApiResponse.Gender.ToLowerInvariant().Trim() != "female")
                    {
                        characterSheetFromLLMApiResponse.PenisSize = "Average (5 inches)";
                    }

                    currentCharacterSheetsInstancesInChat.CharacterSheetInstances.Add(new CharacterSheetInstance
                    {
                        CharacterId = links.CharacterId,
                        CharacterSheetInstanceId = Guid.NewGuid().ToString(),
                        CharacterSheetId = dbModelCharacterSheet.CharacterSheetId,
                        CharacterSheet = new CharacterSheet
                        {
                            AgeGroup = characterSheetFromLLMApiResponse.AgeGroup,
                            AgeGroupAppearance = characterSheetFromLLMApiResponse.AgeGroupAppearance,
                            Attractiveness = characterSheetFromLLMApiResponse.Attractiveness,
                            Behavior = characterSheetFromLLMApiResponse.Behavior,
                            BirthdayDate = characterSheetFromLLMApiResponse.BirthdayDate,
                            BodyType = characterSheetFromLLMApiResponse.BodyType,
                            BreastsSize = characterSheetFromLLMApiResponse.BreastsSize,
                            AreolasSize = characterSheetFromLLMApiResponse.AreolasSize,
                            AreolasDetails = characterSheetFromLLMApiResponse.AreolasDetails,
                            AreolasColor = characterSheetFromLLMApiResponse.AreolasColor,
                            ClothesPreference = characterSheetFromLLMApiResponse.ClothesPreference,
                            CombatAffinityAttack = characterSheetFromLLMApiResponse.CombatAffinityAttack,
                            CombatAffinityDefense = characterSheetFromLLMApiResponse.CombatAffinityDefense,
                            Dislikes = characterSheetFromLLMApiResponse.Dislikes,
                            EarShape = characterSheetFromLLMApiResponse.EarShape,
                            EyeColor = characterSheetFromLLMApiResponse.EyeColor,
                            Fears = characterSheetFromLLMApiResponse.Fears,
                            FirstName = characterSheetFromLLMApiResponse.FirstName,
                            Gender = characterSheetFromLLMApiResponse.Gender,
                            Genitals = characterSheetFromLLMApiResponse.Genitals,
                            PenisSize = characterSheetFromLLMApiResponse.PenisSize,
                            GoalsForNextYear = characterSheetFromLLMApiResponse.GoalsForNextYear,
                            HairColor = characterSheetFromLLMApiResponse.HairColor,
                            HairStyle = characterSheetFromLLMApiResponse.HairStyle,
                            Height = characterSheetFromLLMApiResponse.Height,
                            Kinks = characterSheetFromLLMApiResponse.Kinks,
                            LastName = characterSheetFromLLMApiResponse.LastName,
                            Likes = characterSheetFromLLMApiResponse.Likes,
                            LongTermGoals = characterSheetFromLLMApiResponse.LongTermGoals,
                            Mannerisms = characterSheetFromLLMApiResponse.Mannerisms,
                            PathfinderAttributesValues = characterSheetFromLLMApiResponse.PathfinderAttributesValues,
                            PathfinderSkillsValues = characterSheetFromLLMApiResponse.PathfinderSkillsValues,
                            PersonalityTraits = characterSheetFromLLMApiResponse.PersonalityTraits,
                            PreferredCombatStyle = characterSheetFromLLMApiResponse.PreferredCombatStyle,
                            Profession = characterSheetFromLLMApiResponse.Profession,
                            Race = characterSheetFromLLMApiResponse.Race,
                            Relationships = characterSheetFromLLMApiResponse.Relationships,
                            Reputation = characterSheetFromLLMApiResponse.Reputation,
                            SecretKinks = characterSheetFromLLMApiResponse.SecretKinks,
                            Secrets = characterSheetFromLLMApiResponse.Secrets,
                            Sexuality = characterSheetFromLLMApiResponse.Sexuality,
                            Skills = characterSheetFromLLMApiResponse.Skills,
                            SkinColor = characterSheetFromLLMApiResponse.SkinColor,
                            SocialAnxiety = characterSheetFromLLMApiResponse.SocialAnxiety,
                            SpeechImpairment = characterSheetFromLLMApiResponse.SpeechImpairment,
                            SpeechPattern = characterSheetFromLLMApiResponse.SpeechPattern,
                            Weaknesses = characterSheetFromLLMApiResponse.Weaknesses,
                            WeaponsProficiency = characterSheetFromLLMApiResponse.WeaponsProficiency,
                            TeethDetails = characterSheetFromLLMApiResponse.TeethDetails,
                            NailsColor = characterSheetFromLLMApiResponse.NailsColor,
                            NailsDetails = characterSheetFromLLMApiResponse.NailsDetails,
                            Eyebrows = characterSheetFromLLMApiResponse.Eyebrows,
                            LipsDetails = characterSheetFromLLMApiResponse.LipsDetails,
                            MagicalEffects = characterSheetFromLLMApiResponse.MagicalEffects,
                            BodyStatus = characterSheetFromLLMApiResponse.BodyStatus,
                            Wounds = characterSheetFromLLMApiResponse.Wounds,
                            LastInteractionWithPlayer = characterSheetFromLLMApiResponse.LastInteractionWithPlayer,
                            LatentMoodForNextInteractionWithPlayer = characterSheetFromLLMApiResponse.LatentMoodForNextInteractionWithPlayer,
                            RecentImportantEvents = characterSheetFromLLMApiResponse.RecentImportantEvents,
                            Arousal = characterSheetFromLLMApiResponse.Arousal,
                        }
                    });

                    // The replaced placeholder keeps what the story built on it (relationships, scene presence)
                    CharacterSheetInstanceStateCarryOver.Copy(
                        characterSheetsToRemove.FirstOrDefault(f => f.CharacterId == links.CharacterId) ?? characterSheetsToRemove.FirstOrDefault(),
                        currentCharacterSheetsInstancesInChat.CharacterSheetInstances.Last());

                    return Task.FromResult(true);
                });
                if (!hasInstancesRow)
                {
                    // There's no fix for this
                    backgroundQueryDbModel.Status = BackgroundQueryStatus.Error;
                    return false;
                }

                if (!isUpdated)
                {
                    LoggingManager.LogToFile("43c70781-064f-493c-8dbf-4e35e992b341", $"Couldn't complete backgroundTask [{backgroundQueryDbModel.BackgroundQueryId}] of Type [{tag}]. Couldn't update characterSheetInstances tied to chatId [{backgroundQueryDbModel.ChatId}] in storage.");
                    backgroundQueryDbModel.Content = null;
                    backgroundQueryDbModel.Status = BackgroundQueryStatus.Pending;
                    backgroundQueryDbModel.RetryCount++;
                    return false;
                }

                // At this point, the character AND the character sheet were created successfully in the storage, we need to queue a backgroundQuery to create the illustration data.
                await QueueBackgroundQueryToCreateCharacterSheetAsync(characterSheetDbModel);

                backgroundQueryDbModel.EndFocusedGenerationDateTimeUtc = DateTime.UtcNow;
                backgroundQueryDbModel.Status = BackgroundQueryStatus.Completed;
                return true;
            } catch (Exception e)
            {
                LoggingManager.LogToFile("e1a930bf-c017-4ec8-a088-ce2abe84c371", $"Couldn't complete backgroundTask [{backgroundQueryDbModel.BackgroundQueryId}]. Task will be set to Pending status for re-generation.", e);
                backgroundQueryDbModel.Content = null;
                backgroundQueryDbModel.Status = BackgroundQueryStatus.Pending;
                backgroundQueryDbModel.RetryCount++;
                return false;
            }
        }

        private async Task QueueBackgroundQueryToCreateCharacterSheetAsync(CharacterSheetDbModel characterSheetDbModel)
        {
            if (characterSheetDbModel == null)
                return;

            CreateBackgroundQueryQueryModel addCharacterSheetForCharacterQueryModel = new()
            {
                ChatId = backgroundQueryDbModel.ChatId,
                Priority = BackgroundQueryPriority.Lowest,
                LinkedId = JsonCommonSerializer.SerializeToString(new ShareableNewCharacterLinks { InteractiveUserInputQueryId = backgroundQueryDbModel.LinkedId, CharacterId = characterSheetDbModel.CharacterId }),// Keep link to the initial InteractiveUserInputQuery
                Tags = [BackgroundQuerySystemTags.illustrationPromptInjectionForCharacterAvatar.ToString()],
                DependenciesTags = [
                    BackgroundQuerySystemTags.main.ToString(),
                    BackgroundQuerySystemTags.charactersCohesionEnforcement.ToString(),
                    BackgroundQuerySystemTags.reflection.ToString(),
                    BackgroundQuerySystemTags.relevantSummaries.ToString(),
                    BackgroundQuerySystemTags.sceneTracker.ToString(),
                    BackgroundQuerySystemTags.skillChecksInitiator.ToString(),
                    BackgroundQuerySystemTags.proseGuardian.ToString(),
                    BackgroundQuerySystemTags.sceneAnalyze.ToString(),
                ],
            };

            await storageService.AddBackgroundQueryAsync(addCharacterSheetForCharacterQueryModel);
        }
    }
}
