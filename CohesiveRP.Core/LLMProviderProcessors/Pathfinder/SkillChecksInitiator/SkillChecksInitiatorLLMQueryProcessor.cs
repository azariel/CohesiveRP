using System.Diagnostics;
using CohesiveRP.Common.Diagnostics;
using CohesiveRP.Common.Utils.Parsers;
using CohesiveRP.Core.LLMProviderManager;
using CohesiveRP.Core.LLMProviderProcessors.Pathfinder.CharactersMutations;
using CohesiveRP.Core.LLMProviderProcessors.Pathfinder.SkillChecksInitiator.BusinessObjects;
using CohesiveRP.Core.PromptContext.Abstractions;
using CohesiveRP.Core.PromptContext.Builders;
using CohesiveRP.Core.Services;
using CohesiveRP.Core.Services.LLMApiProvider;
using CohesiveRP.Core.Services.Summary;
using CohesiveRP.Storage.DataAccessLayer.AIQueries;
using CohesiveRP.Storage.DataAccessLayer.BackgroundQueries.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.Chats;
using CohesiveRP.Storage.DataAccessLayer.Pathfinder.CharacterSheetInstances.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.Pathfinder.ChatCharactersRolls.BusinessObjects;
using CohesiveRP.Storage.DTOs.SkillChecks;
using CohesiveRP.Storage.QueryModels.Chat;
using CohesiveRP.Storage.Utils.Characters;

namespace CohesiveRP.Core.LLMProviderProcessors.Pathfinder.SkillChecksInitiator
{
    public class SkillChecksInitiatorLLMQueryProcessor : LLMQueryProcessor
    {
        public SkillChecksInitiatorLLMQueryProcessor(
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

        private async Task<bool> HandlePathfinderSkillRollsAsync(string LLMrawResponse)
        {
            try
            {
                // TODO: Actually call the backend to DO the skill checks, compute them and find a way to ADD them to the MAIN backgroundQuery
                // javais pensé à ne garder que les skill checks de chaque chars dans une row par chat, mais pour la partie injection dans le contexte, il nous faudrait le reasoning
                // peut-être garder les 3 derniers reasonings pour chaque skill + le résultat du Dice pendant genre 20 messages. après 20 messages, on garde les 3 reasonings (puisqu'ils rollover), on clear le Dice et that's it. Quand on va rerouler un Dice pour ce skill pour ce char la prochaine fois, les reasonings vont rollover, on va avoir 2 vieux et un récent, on roll et paf, on garde pendant 20 messagees

                // Start by validating the llm response. It should be a valid json
                LLMPathfinderCharactersSkillChecksScene CharactersSkillChecks = null;

                try
                {
                    CharactersSkillChecks = LLMResponseParser.ParseFromApiMessageContent<LLMPathfinderCharactersSkillChecksScene>(LLMrawResponse);
                } catch (Exception)
                {
                    LoggingManager.LogToFile("8dae9f1a-2a6b-43b8-a2ad-c28776909dd6", $"The response from the LLM for the Pathfinder CharactersSkillChecksInitiator failed. The Json structure is incorrect. Ignoring.");
                    return false;
                }

                ChatCharactersRollsDbModel chatCharactersRollsDbModel = await storageService.GetChatCharactersRollsByChatIdAsync(backgroundQueryDbModel.ChatId);

                //var sceneTracker = await storageService.GetSceneTrackerAsync(backgroundQueryDbModel.ChatId);
                //if (sceneTracker?.Content == null)
                //{
                //    LoggingManager.LogToFile("d6233e23-89e0-4fef-a47d-016708c2b3aa", $"SceneTracker tied to chat [{backgroundQueryDbModel.ChatId}] couldn't be found. Ignoring.");
                //    return false;
                //}

                //VisualSceneTracker visualSceneTracker = null;
                //try
                //{
                //    visualSceneTracker = JsonCommonSerializer.DeserializeFromString<VisualSceneTracker>(sceneTracker.Content);
                //} catch (Exception) { }

                //if (visualSceneTracker == null)
                //{
                //    LoggingManager.LogToFile("78df2913-91e4-4aab-8e4b-77e827e7dcae", $"SceneTracker tied to chat [{backgroundQueryDbModel.ChatId}] was in an invalid JSON format. Ignoring.");
                //    return false;
                //}

                // Update the characters in scene from the ones found in the SceneTracker response
                chatCharactersRollsDbModel = await CreateOrUpdateCharactersInSceneAsync(chatCharactersRollsDbModel, CharactersSkillChecks?.AllCharactersByName, backgroundQueryDbModel.ChatId);
                if (chatCharactersRollsDbModel == null)
                {
                    LoggingManager.LogToFile("27331e02-10a1-4101-83c0-307fbaf1d99e", $"The CharactersRolls tied to this chat were empty.");
                    return false;
                }

                // Get the list of characters known for this chat from characterSheetInstances
                var chatDbModel = await storageService.GetChatAsync(backgroundQueryDbModel.ChatId);
                if (chatDbModel == null)
                {
                    LoggingManager.LogToFile("41d7828a-2bd4-4c7b-b9f2-e7c2e7e9f14f", $"The chat tied to the Id [{backgroundQueryDbModel.ChatId}] couldn't be found.");
                    return false;
                }

                CharacterSheetInstancesDbModel characterSheetInstancesDbModel = await storageService.GetCharacterSheetsInstanceByChatIdAsync(backgroundQueryDbModel.ChatId);
                if (characterSheetInstancesDbModel == null)
                {
                    // Create an empty one tied to this chat
                    var newCharacterSheetsInstance = new CharacterSheetInstancesDbModel
                    {
                        ChatId = chatDbModel.ChatId,
                        CharacterSheetInstances = [],
                    };

                    characterSheetInstancesDbModel = await storageService.AddCharacterSheetsInstanceAsync(newCharacterSheetsInstance);
                }

                if (!await CreateMissingCharacterSheetInstancesMatchingACharacterAsync(chatDbModel))
                {
                    return false;
                }

                // The instances were possibly changed under the chat's lock, reload them
                characterSheetInstancesDbModel = await storageService.GetCharacterSheetsInstanceByChatIdAsync(backgroundQueryDbModel.ChatId);
                if (characterSheetInstancesDbModel?.CharacterSheetInstances == null)
                {
                    LoggingManager.LogToFile("5d0e2a7c-9b14-4c68-8f3a-e1b7c4d92a06", $"The characterSheetInstances tied to the chat [{backgroundQueryDbModel.ChatId}] couldn't be found.");
                    return false;
                }

                if (CharactersSkillChecks?.Actions == null || CharactersSkillChecks.Actions.Length <= 0)
                {
                    // reset the player description every time
                    chatCharactersRollsDbModel.PlayerDescription = null;

                    // Update the rolls tied to this character in this chat
                    await storageService.UpdateChatCharactersRollsAsync(chatCharactersRollsDbModel);

                    return true;
                }

                // Order the information we got from the LLM and then process them against storage
                foreach (IGrouping<string, LLMPathfinderCharactersSkillChecksActions> skillChecksByCharacter in CharactersSkillChecks.Actions
                    .GroupBy(g => g.CharacterName.ToLowerInvariant().Trim())
                    .Where(w => !string.IsNullOrWhiteSpace(w.Key))
                    .ToArray())
                {
                    List<SkillCheckQuery> queries = new();
                    foreach (LLMPathfinderCharactersSkillChecksActions element in skillChecksByCharacter)
                    {
                        if (!Enum.TryParse(element.ActionCategory, out PathfinderSkills actionCategory))
                        {
                            // Just skip
                            continue;
                        }

                        var existingQuery = queries.FirstOrDefault(a => a.ActionCategory == actionCategory);
                        if (existingQuery != null)
                        {
                            // Simply add the reasoning to the list and that's it
                            existingQuery.Guides.Add(new SkillCheckReasoningGuide
                            {
                                Reasoning = element.Reasoning,
                                ReactionFromOtherCharactersWhenFailingSkillCheck = element.ReactionFromOtherCharactersWhenFailingSkillCheck,
                                ReactionFromOtherCharactersWhenSucceedingSkillCheck = element.ReactionFromOtherCharactersWhenSucceedingSkillCheck
                            });
                            existingQuery.CharactersWhoCanResist.AddRange(element.CharactersWhoCanResist);
                            continue;
                        }

                        queries.Add(new SkillCheckQuery
                        {
                            ActionCategory = actionCategory,
                            CharactersWhoCanResist = element.CharactersWhoCanResist,
                            Bonus = element.Bonus,
                            Guides = [new SkillCheckReasoningGuide
                            {
                                Reasoning = element.Reasoning,
                                ReactionFromOtherCharactersWhenFailingSkillCheck = element.ReactionFromOtherCharactersWhenFailingSkillCheck,
                                ReactionFromOtherCharactersWhenSucceedingSkillCheck = element.ReactionFromOtherCharactersWhenSucceedingSkillCheck
                            }],
                        });
                    }

                    // Finally, process the structured information against the backend. We want keep track of the reasonings and roll the dice when required. The final info will get persisted in storage
                    chatCharactersRollsDbModel = await ProcessSkillCheckQueriesAsync(chatDbModel, chatCharactersRollsDbModel, characterSheetInstancesDbModel, skillChecksByCharacter.Key, queries, CharactersSkillChecks.AllCharactersByName);
                }

                // reset the player description every time
                chatCharactersRollsDbModel.PlayerDescription = null;

                // Remove the character rolls for the characters that are NOT in the scene anymore to avoid confusing the LLM
                chatCharactersRollsDbModel.ChatCharactersRolls = await RemoveSkillChecksFromCharactersNotInScene(chatCharactersRollsDbModel, chatDbModel.ChatId);

                // Remove empty characters with no rolls
                if (chatCharactersRollsDbModel.ChatCharactersRolls != null && chatCharactersRollsDbModel.ChatCharactersRolls.Count > 0)
                {
                    foreach (var rollsCharacter in chatCharactersRollsDbModel.ChatCharactersRolls)
                    {
                        rollsCharacter.Rolls.RemoveAll(r => r.NbRemainingInjectionTurns <= 0);
                    }

                    chatCharactersRollsDbModel.ChatCharactersRolls.RemoveAll(r => r.Rolls.Count <= 0);
                }

                // Update the rolls tied to this character in this chat
                if (!await storageService.UpdateChatCharactersRollsAsync(chatCharactersRollsDbModel))
                {
                    LoggingManager.LogToFile("f5125dad-002a-4466-b3d6-b72ecb7554b5", $"Couldn't Update the ChatCharactersRolls row for Chat [{chatDbModel.ChatId}] in storage.");
                    return false;
                }

                return true;

            } catch (Exception)
            {
                return false;
            }
        }

        private async Task<List<ChatCharacterRolls>> RemoveSkillChecksFromCharactersNotInScene(ChatCharactersRollsDbModel chatCharactersRollsDbModel, string chatId)
        {
            if (chatCharactersRollsDbModel == null)
            {
                return null;
            }

            var characterSheetInstances = await storageService.GetCharacterSheetsInstanceByChatIdAsync(chatId);

            List<ChatCharacterRolls> cleanedUpRolls = new();
            foreach (var roll in chatCharactersRollsDbModel.ChatCharactersRolls)
            {
                var characterSheetInstance = characterSheetInstances.CharacterSheetInstances.FirstOrDefault(f => f.CharacterSheetInstanceId == roll.CharacterSheetInstanceId);
                if (characterSheetInstance == null)
                {
                    // Invalid roll, the character don't have a characterSheetInstance
                    continue;
                }

                if (!CharacterSheetInstanceHelper.IsCharacterSheetInScene(characterSheetInstance.CharacterSheet, chatCharactersRollsDbModel.CharacterNamesInScene?.ToArray()))
                {
                    // The NPC has left the scene, its roll becomes invalid
                    continue;
                }



                cleanedUpRolls.Add(roll);
            }

            return cleanedUpRolls;
        }

        private async Task<ChatCharactersRollsDbModel> CreateOrUpdateCharactersInSceneAsync(ChatCharactersRollsDbModel chatCharactersRollsDbModel, string[] allCharactersByName, string chatId)
        {
            if (allCharactersByName == null || allCharactersByName.Length <= 0)
                return chatCharactersRollsDbModel;

            if (chatCharactersRollsDbModel == null)
            {
                chatCharactersRollsDbModel = new ChatCharactersRollsDbModel
                {
                    ChatId = chatId,
                    CharacterNamesInScene = allCharactersByName.ToList(),
                    ChatCharactersRolls = [],
                };

                chatCharactersRollsDbModel = await storageService.AddChatCharactersRollsAsync(chatCharactersRollsDbModel);
                if (chatCharactersRollsDbModel == null)
                {
                    LoggingManager.LogToFile("460d25ff-8c75-48c2-96da-f84447213b22", $"Couldn't Add a new ChatCharactersRolls in storage.");
                    return chatCharactersRollsDbModel;
                }

                return chatCharactersRollsDbModel;
            }

            chatCharactersRollsDbModel.CharacterNamesInScene = allCharactersByName.ToList();
            await storageService.UpdateChatCharactersRollsAsync(chatCharactersRollsDbModel);
            return chatCharactersRollsDbModel;
        }

        private CharacterSheetInstance FindCharacterSheetInstanceFromCharacterName(List<CharacterSheetInstance> characterSheetInstances, string characterName)
        {
            string characterNameLower = characterName.ToLowerInvariant().Trim();
            var selectedCharacterSheetInstance = characterSheetInstances?.FirstOrDefault(f =>
            f.CharacterSheet.FirstName?.ToLowerInvariant().Trim() == characterNameLower ||
            f.CharacterSheet.LastName?.ToLowerInvariant().Trim() == characterNameLower ||
            $"{f.CharacterSheet.FirstName?.ToLowerInvariant().Trim()} {f.CharacterSheet.LastName?.ToLowerInvariant().Trim()}" == characterNameLower);

            return selectedCharacterSheetInstance;
        }

        private async Task<bool> CreateMissingCharacterSheetInstancesMatchingACharacterAsync(ChatDbModel chatDbModel)
        {
            if (chatDbModel == null)
            {
                return false;
            }

            // TODO: move this into when we ADD or REMOVE a character(s) to a specific chat instead! It takes more performance by putting it here since we're evaluating it every time
            // Get the characters currently linked to the chat
            var charactersSheetsInChat = await storageService.GetCharacterSheetsAsync();// TODO: func give the array of characters
            charactersSheetsInChat = charactersSheetsInChat.Where(w => chatDbModel.CharacterIds.Any(a => a == w.CharacterId) || chatDbModel.PersonaId == w.PersonaId).ToArray();

            // Read and write the instances row inside the chat's lock so a concurrent writer cannot be overwritten
            bool isRowValid = false;
            bool hasInstancesToAdd = false;
            bool isSaved = await storageService.MutateCharacterSheetInstancesAsync(chatDbModel.ChatId, async characterSheetInstancesDbModel =>
            {
                if (characterSheetInstancesDbModel.CharacterSheetInstances == null)
                {
                    return false;
                }

                isRowValid = true;
                List<CharacterSheetInstance> instancesToAdd = new();
                foreach (string characterIdLinkedToTheChat in chatDbModel.CharacterIds)
                {
                    CharacterSheetInstance resetInstance = null;

                    // Make sure that we have a CharacterSheetInstance for this character
                    var currentCharacterSheetInstances = characterSheetInstancesDbModel.CharacterSheetInstances.Where(w => w.CharacterId == characterIdLinkedToTheChat);
                    if (currentCharacterSheetInstances.Any())
                    {
                        var current = currentCharacterSheetInstances.First();
                        var characterSheetBlueprint = await storageService.GetCharacterSheetByCharacterIdAsync(characterIdLinkedToTheChat);
                        if (characterSheetBlueprint?.CharacterSheet != null && (current.CharacterSheet == null || string.IsNullOrWhiteSpace(current.CharacterSheet.FirstName)))
                        {
                            // There's a characterSheetInstance for this characterId, but it's most likely corrupted, reset it
                            characterSheetInstancesDbModel.CharacterSheetInstances.Remove(current);
                            resetInstance = current;
                        } else
                        {
                            continue;
                        }
                    }

                    // Get the blueprint if any
                    var characterSheetObj = charactersSheetsInChat.FirstOrDefault(w => w.CharacterId == characterIdLinkedToTheChat);

                    // Create a new characterSheetInstance
                    if (characterSheetObj != null)
                    {
                        // We have a characterSheet (blueprint), use that to spawn an instance out of it for our chat
                        var spawnedInstance = new CharacterSheetInstance
                        {
                            CharacterId = characterIdLinkedToTheChat,
                            CharacterSheetInstanceId = Guid.NewGuid().ToString(),
                            CharacterSheetId = characterSheetObj.CharacterSheetId,
                            CharacterSheet = characterSheetObj.CharacterSheet,
                        };

                        // A reset instance keeps what the story built on it (relationships, scene presence)
                        CharacterSheetInstanceStateCarryOver.Copy(resetInstance, spawnedInstance);
                        instancesToAdd.Add(spawnedInstance);
                    } else
                    {
                        // We DON'T have a blueprint, create an average characterSheet for this character
                        // TODO: queue a backgroundQuery to update this characterSheetInstance by scanning the persona information + chat ?
                        // NOTE: removing this would break a few things as we expect ALL characters in a scene to own a characterSheetInstance. For example, we're removing the rolls from any characters without a characterSheetInstance every turn.
                        var character = await storageService.GetCharacterByIdAsync(characterIdLinkedToTheChat);

                        if (!string.IsNullOrWhiteSpace(character?.Name))
                        {
                            instancesToAdd.Add(new CharacterSheetInstance
                            {
                                CharacterId = characterIdLinkedToTheChat,
                                CharacterSheetInstanceId = Guid.NewGuid().ToString(),
                                CharacterSheetId = null,
                                CharacterSheet = new CharacterSheet()
                                {
                                    FirstName = character.Name,
                                },
                            });
                        }
                    }
                }

                // Also handle the persona one if required
                var personaCharacterSheet = charactersSheetsInChat.FirstOrDefault(f => f.PersonaId == chatDbModel.PersonaId);
                var persona = await storageService.GetPersonaByIdAsync(chatDbModel.PersonaId);

                if (persona != null)
                {
                    var existingCharacterSheetInstance = characterSheetInstancesDbModel.CharacterSheetInstances.FirstOrDefault(f => f.PersonaId == persona.PersonaId);
                    if (existingCharacterSheetInstance != null)
                    {
                        var characterSheetBlueprints = await storageService.GetCharacterSheetsByFuncAsync(f => f.PersonaId == chatDbModel.PersonaId);
                        var characterSheetBlueprint = characterSheetBlueprints.FirstOrDefault();
                        if (characterSheetBlueprint != null && (existingCharacterSheetInstance.CharacterSheet == null || string.IsNullOrWhiteSpace(existingCharacterSheetInstance.CharacterSheet.FirstName)))
                        {
                            // There's a characterSheetInstance for this characterId, but it's most likely corrupted, reset it
                            characterSheetInstancesDbModel.CharacterSheetInstances.Remove(existingCharacterSheetInstance);
                            existingCharacterSheetInstance = null;
                        }
                    }

                    if (existingCharacterSheetInstance == null)
                    {
                        // We don't have a characterSheetInstance in storage, we need one
                        if (personaCharacterSheet?.CharacterSheet != null)
                        {
                            // We have a characterSheet (blueprint), use that to spawn an instance out of it for our chat
                            instancesToAdd.Add(new CharacterSheetInstance
                            {
                                PersonaId = persona.PersonaId,
                                CharacterSheetInstanceId = Guid.NewGuid().ToString(),
                                CharacterSheetId = personaCharacterSheet.CharacterSheetId,
                                CharacterSheet = personaCharacterSheet.CharacterSheet,
                            });
                        }
                    }
                }

                if (instancesToAdd.Count > 0)
                {
                    characterSheetInstancesDbModel.CharacterSheetInstances.AddRange(instancesToAdd);
                    hasInstancesToAdd = true;
                    return true;
                }

                return false;
            });

            return isRowValid && (!hasInstancesToAdd || isSaved);
        }

        private async Task<ChatCharactersRollsDbModel> ProcessSkillCheckQueriesAsync(ChatDbModel chatDbModel, ChatCharactersRollsDbModel chatCharactersRollsDbModel, CharacterSheetInstancesDbModel characterSheetInstancesDbModel, string characterName, List<SkillCheckQuery> queries, string[] charactersInScene)
        {
            if (queries == null)
                return chatCharactersRollsDbModel;

            // Find the character from the available character sheet instances
            var selectedCharacterSheetInstance = FindCharacterSheetInstanceFromCharacterName(characterSheetInstancesDbModel?.CharacterSheetInstances, characterName);
            if (selectedCharacterSheetInstance == null)
            {
                LoggingManager.LogToFile("a85eaba3-be91-41bd-b670-570af6c75bd2", $"Couldn't Add a new ChatCharactersRolls row for CharacterSheetInstance in storage for character [{characterName}] since that characterName couldn't be found in the available characterSheetInstances tied to the chatId [{chatDbModel.ChatId}].");
                return chatCharactersRollsDbModel;
            }

            if (chatCharactersRollsDbModel == null)
            {
                var addNewRollDbModel = new ChatCharactersRollsDbModel
                {
                    ChatId = backgroundQueryDbModel.ChatId,
                    ChatCharactersRolls = [new ChatCharacterRolls { CharacterSheetInstanceId = selectedCharacterSheetInstance.CharacterSheetInstanceId, Rolls = [] }],
                };

                var queryResult = await storageService.AddChatCharactersRollsAsync(addNewRollDbModel);
                if (queryResult == null)
                {
                    LoggingManager.LogToFile("545bc836-005e-4085-bb59-600a06e4f7f4", $"Couldn't Add a new ChatCharactersRolls row for CharacterSheetInstanceId [{selectedCharacterSheetInstance.CharacterSheetInstanceId}] in storage for new character [{characterName}].");
                    return chatCharactersRollsDbModel;
                }

                chatCharactersRollsDbModel = queryResult;
            }

            ChatCharacterRolls persistentCharacterRolls = chatCharactersRollsDbModel.ChatCharactersRolls?.FirstOrDefault(a => a.CharacterSheetInstanceId == selectedCharacterSheetInstance.CharacterSheetInstanceId);

            // If we dont' have an entry in the chat characters rolls row, we'll add an empty for (for this specific character sheet instance)
            if (persistentCharacterRolls == null)
            {
                if (chatCharactersRollsDbModel.ChatCharactersRolls == null)
                {
                    chatCharactersRollsDbModel.ChatCharactersRolls = new List<ChatCharacterRolls>(){
                    new ChatCharacterRolls
                    {
                        CharacterSheetInstanceId = selectedCharacterSheetInstance.CharacterSheetInstanceId,
                        Rolls = [],
                    }
                };
                } else
                {
                    chatCharactersRollsDbModel.ChatCharactersRolls.Add(new ChatCharacterRolls
                    {
                        CharacterSheetInstanceId = selectedCharacterSheetInstance.CharacterSheetInstanceId,
                        Rolls = [],
                    });
                }

                if (!await storageService.UpdateChatCharactersRollsAsync(chatCharactersRollsDbModel))
                {
                    LoggingManager.LogToFile("ae823f24-ddd3-48bb-8bd6-ba3f82efed47", $"Couldn't Update chatCharactersRolls tied to chat [{chatCharactersRollsDbModel.ChatId}] in storage for new character [{characterName}].");
                    return chatCharactersRollsDbModel;
                }

                persistentCharacterRolls = chatCharactersRollsDbModel.ChatCharactersRolls.FirstOrDefault(a => a.CharacterSheetInstanceId == selectedCharacterSheetInstance.CharacterSheetInstanceId);
                if (persistentCharacterRolls == null)// a bit paranoia here...eh
                {
                    LoggingManager.LogToFile("1e1d3b42-87a1-4a0f-a9c5-603fd64c9046", $"Can't find the character sheet instance [{selectedCharacterSheetInstance.CharacterSheetInstanceId}] rolls in chat [{chatDbModel.ChatId}].");
                    return chatCharactersRollsDbModel;
                }
            }

            var characterSheetInstancesInScene = charactersInScene?.Select(s => FindCharacterSheetInstanceFromCharacterName(characterSheetInstancesDbModel?.CharacterSheetInstances, s))?.ToList();
            if (characterSheetInstancesInScene != null)
            {
                characterSheetInstancesInScene = characterSheetInstancesInScene.Where(w => w?.CharacterSheetInstanceId != null).ToList();
            }


            foreach (SkillCheckQuery query in queries)
            {
                // Add a default characterSheetInstance for the characters that don't have one
                if (query.CharactersWhoCanResist != null)
                {
                    foreach (string characterNameWhoCanResist in query.CharactersWhoCanResist)
                    {
                        var characterWhoCanResistSheetInstance = FindCharacterSheetInstanceFromCharacterName(characterSheetInstancesDbModel?.CharacterSheetInstances, characterNameWhoCanResist);
                        if (characterWhoCanResistSheetInstance == null)
                        {
                            characterSheetInstancesInScene.Add(new CharacterSheetInstance()
                            {
                                CharacterSheetId = Guid.NewGuid().ToString(),
                                CharacterSheetInstanceId = Guid.NewGuid().ToString(),
                                CharacterSheet = new CharacterSheet
                                {
                                    FirstName = characterNameWhoCanResist,
                                }
                            });
                        }
                    }
                }

                // Resolve the resist list into CharacterSheetInstanceIds, now that everyone in it is guaranteed to exist in characterSheetInstancesInScene
                var resistingCharacterSheetInstanceIds = query.CharactersWhoCanResist?
                    .Select(name => FindCharacterSheetInstanceFromCharacterName(characterSheetInstancesInScene, name)?.CharacterSheetInstanceId)
                    .Where(id => id != null)
                    .ToHashSet();

                ChatCharacterRoll roll = persistentCharacterRolls.Rolls.FirstOrDefault(f => f.ActionCategory == query.ActionCategory);

                if (roll == null)
                {
                    // A roll for Charisma for example will stick for a few messages, to give a momentum
                    var freezeValue = new Random(DateTime.Now.Millisecond).Next(1, 4);

                    // Create a new roll
                    roll = new ChatCharacterRoll
                    {
                        ActionCategory = query.ActionCategory,
                        Guides = query.Guides,
                        NbRemainingInjectionTurns = 1,
                        NbRemainingRollFreeze = freezeValue,
                        CharactersInScene = FilterCharactersInScene(characterSheetInstancesInScene.ToArray(), selectedCharacterSheetInstance.CharacterSheetInstanceId),
                        Value = await GenerateNewRollForCharacterForSkillCheckAsync(selectedCharacterSheetInstance, query.ActionCategory, query.Bonus),// Generate a new value using the character sheet (or average if no character sheet)
                        Bonus = query.Bonus
                    };

                    // Generate counter rolls for characters in scene if required
                    await GenerateCounterRollsForCharactersInSceneAsync(roll, characterSheetInstancesInScene.ToArray(), resistingCharacterSheetInstanceIds);

                    persistentCharacterRolls.Rolls.Add(roll);
                    continue;
                }

                // Update existing roll
                if (roll.NbRemainingInjectionTurns > 0)
                {
                    // Roll older guides, inject new one(s)
                    roll.Guides = RemoveOldestXGuides(roll.Guides, query.Guides.Count);
                    roll.Guides.AddRange(query.Guides);
                } else
                {
                    roll.Guides.Clear();
                    roll.Guides.AddRange(query.Guides);
                    roll.CharactersInScene = FilterCharactersInScene(characterSheetInstancesInScene.ToArray(), selectedCharacterSheetInstance.CharacterSheetInstanceId);
                    roll.NbRemainingInjectionTurns = 1;
                }

                if (roll.NbRemainingRollFreeze <= 0)
                {
                    // That roll is now deemed too old and must be rolled again
                    roll.Value = await GenerateNewRollForCharacterForSkillCheckAsync(selectedCharacterSheetInstance, query.ActionCategory, query.Bonus);
                    roll.Bonus = query.Bonus;
                }

                roll.CharactersInScene = FilterCharactersInScene(characterSheetInstancesInScene.ToArray(), selectedCharacterSheetInstance.CharacterSheetInstanceId);

                // Generate counter rolls for characters in scene if required
                await GenerateCounterRollsForCharactersInSceneAsync(roll, characterSheetInstancesInScene.ToArray(), resistingCharacterSheetInstanceIds);
            }

            return chatCharactersRollsDbModel;
        }

        private async Task GenerateCounterRollsForCharactersInSceneAsync(ChatCharacterRoll roll, CharacterSheetInstance[] characterSheetInstancesInScene, HashSet<string> resistingCharacterSheetInstanceIds, bool generateAverageCharacterSheetWhenNotFound = true)
        {
            if (resistingCharacterSheetInstanceIds == null)
                return;

            foreach (CharacterInScene otherCharacterInScene in roll.CharactersInScene)
            {
                CharacterSheetInstance characterSheetInstance = null;

                // Only characters the LLM flagged as able to resist this specific check get a counter roll
                if (resistingCharacterSheetInstanceIds.Contains(otherCharacterInScene.CharacterSheetInstanceId))
                {
                    characterSheetInstance = characterSheetInstancesInScene?.FirstOrDefault(f => f.CharacterSheetInstanceId == otherCharacterInScene.CharacterSheetInstanceId);
                }

                if (characterSheetInstance == null)
                {
                    continue;
                }

                switch (roll.ActionCategory)
                {
                    case PathfinderSkills.Deception:
                    {
                        var otherCharacterRoll = new CharacterInSceneCounterRoll
                        {
                            Attribute = PathfinderAttributes.Discernment,
                            Value = await GenerateNewRollForCharacterForAttributeCheckAsync(characterSheetInstance, PathfinderAttributes.Discernment, roll.Bonus),
                        };

                        otherCharacterInScene.CharacterInSceneCounterRoll = otherCharacterRoll;
                        break;
                    }

                    case PathfinderSkills.Charisma:
                    case PathfinderSkills.Intimidation:
                    {
                        var otherCharacterRoll = new CharacterInSceneCounterRoll
                        {
                            Attribute = PathfinderAttributes.Willpower,
                            Value = await GenerateNewRollForCharacterForAttributeCheckAsync(characterSheetInstance, PathfinderAttributes.Willpower, roll.Bonus),
                        };

                        otherCharacterInScene.CharacterInSceneCounterRoll = otherCharacterRoll;
                        break;
                    }

                    case PathfinderSkills.Thievery:
                    case PathfinderSkills.Stealth:
                    {
                        var otherCharacterRoll = new CharacterInSceneCounterRoll
                        {
                            Attribute = PathfinderAttributes.Perception,
                            Value = await GenerateNewRollForCharacterForAttributeCheckAsync(characterSheetInstance, PathfinderAttributes.Perception, roll.Bonus),
                        };

                        otherCharacterInScene.CharacterInSceneCounterRoll = otherCharacterRoll;
                        break;
                    }
                }
            }
        }

        private CharacterInScene[] FilterCharactersInScene(CharacterSheetInstance[] input, string characterToIgnore)
        {
            return input?.Select(s => new CharacterInScene { CharacterSheetInstanceId = s.CharacterSheetInstanceId, CharacterName = s.CharacterSheet?.FirstName }).Where(w => w.CharacterSheetInstanceId != characterToIgnore).ToArray() ?? [];
        }

        private List<SkillCheckReasoningGuide> RemoveOldestXGuides(List<SkillCheckReasoningGuide> guides, int nbGuidesToRemove)
        {
            if (guides.Count < 5 - nbGuidesToRemove)
            {
                return guides;// There's still space
            }

            var outValue = guides.Skip(nbGuidesToRemove).ToList();
            return outValue;
        }

        private async Task<int> GetModifierFromSkillAsync(CharacterSheetInstance selectedCharacterSheetInstance, PathfinderSkills skill)
        {
            int value = selectedCharacterSheetInstance?.CharacterSheet?.PathfinderSkillsValues?.FirstOrDefault(f => f.SkillType == skill)?.Value ?? 10;

            // TODO: find a more elegant way of handling this? Is this correctly balanced?
            if (value >= 21) return 6;
            else if (value >= 20) return 5;
            else if (value >= 18) return 4;
            else if (value >= 16) return 3;
            else if (value >= 14) return 2;
            else if (value >= 12) return 1;
            else if (value >= 10) return 0;
            else if (value >= 9) return -1;
            else if (value >= 8) return -2;
            else if (value >= 7) return -3;
            else if (value >= 6) return -4;
            else if (value >= 5) return -5;
            else if (value >= 3) return -6;
            else if (value >= 2) return -7;
            else if (value >= 0) return -8;

            return 0;
        }

        private async Task<int> GetModifierFromAttributeAsync(CharacterSheetInstance selectedCharacterSheetInstance, PathfinderAttributes attribute)
        {
            int value = selectedCharacterSheetInstance?.CharacterSheet?.PathfinderAttributesValues?.FirstOrDefault(f => f.AttributeType == attribute)?.Value ?? 10;

            if (value >= 21) return 7;
            else if (value >= 20) return 5;
            else if (value >= 18) return 4;
            else if (value >= 16) return 3;
            else if (value >= 14) return 2;
            else if (value >= 12) return 1;
            else if (value >= 10) return 0;
            else if (value >= 9) return -1;
            else if (value >= 8) return -2;
            else if (value >= 7) return -3;
            else if (value >= 6) return -4;
            else if (value >= 5) return -5;
            else if (value >= 3) return -6;
            else if (value >= 2) return -7;
            else if (value >= 0) return -8;

            return 0;
        }

        private async Task<int> GenerateNewRollForCharacterForSkillCheckAsync(CharacterSheetInstance selectedCharacterSheetInstance, PathfinderSkills skill, int bonus)
        {
            var modifier = await GetModifierFromSkillAsync(selectedCharacterSheetInstance, skill);
            await Task.Delay(15);// Random rolls fix to avoid exact same random value
            int randomRoll = new Random(DateTime.Now.Millisecond).Next(1, 21);// [1-20]

            if (randomRoll >= 20)
                return 20;

            if (randomRoll <= 1)
                return 1;

            // Apply environmental and situational bonus
            int definitiveBonus = Math.Max(-2, Math.Min(4, bonus));
            randomRoll += definitiveBonus;

            return Math.Min(19, Math.Max(2, randomRoll + modifier));
        }

        private async Task<int> GenerateNewRollForCharacterForAttributeCheckAsync(CharacterSheetInstance selectedCharacterSheetInstance, PathfinderAttributes attribute, int bonus)
        {
            var modifier = await GetModifierFromAttributeAsync(selectedCharacterSheetInstance, attribute);
            await Task.Delay(15);// Random rolls fix to avoid exact same random value
            int randomRoll = new Random(DateTime.Now.Millisecond).Next(1, 21);// [1-20]

            if (randomRoll >= 20)
                return 20;

            if (randomRoll <= 1)
                return 1;

            // Apply environmental and situational bonus
            int definitiveBonus = Math.Max(-2, Math.Min(4, bonus));
            randomRoll += definitiveBonus;

            return Math.Min(19, Math.Max(2, randomRoll + modifier));
        }

        public override async Task<bool> ProcessCompletedQueryAsync()
        {
            if (!await base.ProcessCompletedQueryAsync())
            {
                backgroundQueryDbModel.Content = null;
                backgroundQueryDbModel.Status = BackgroundQueryStatus.Pending;// re-queue
                backgroundQueryDbModel.RetryCount++;
                return false;
            }

            // Deserialize the generic content into a valid SkillsChecksInitiator
            try
            {
                LLMApiResponseMessage LLMmessage = messages.LastOrDefault();

                // Delay the completion handling until we have a recent SceneTracker response. But limit it to 2 minutes of delay to avoid infinite wait.
                BackgroundQueryDbModel[] processingTasks = null;
                Stopwatch stopwatch = Stopwatch.StartNew();
                while (stopwatch.ElapsedMilliseconds < 120000)
                {
                    processingTasks = await storageService.GetPendingOrProcessingBackgroundQueryAsync();
                    bool sceneTrackerBackgroundTaskInProcess = processingTasks.Any(t => t.Tags.Contains(BackgroundQuerySystemTags.sceneTracker.ToString()));
                    if (!sceneTrackerBackgroundTaskInProcess)
                        break;

                    await Task.Delay(2000);
                }

                stopwatch.Stop();

                processingTasks = await storageService.GetPendingOrProcessingBackgroundQueryAsync();
                if (processingTasks != null && !processingTasks.All(t => t.Tags.Contains(BackgroundQuerySystemTags.sceneTracker.ToString())))
                {
                    if (!await HandlePathfinderSkillRollsAsync(LLMmessage.Content))
                    {
                        // Ignoring for now
                        //backgroundQueryDbModel.Content = null;
                        //backgroundQueryDbModel.Status = BackgroundQueryStatus.Pending;
                        //return;
                    }
                }

                backgroundQueryDbModel.EndFocusedGenerationDateTimeUtc = DateTime.UtcNow;
                backgroundQueryDbModel.Status = BackgroundQueryStatus.Completed;
                return true;
            } catch (Exception e)
            {
                LoggingManager.LogToFile("025c0b1d-cfef-4a20-bab7-8bde505060be", $"Couldn't complete backgroundTask [{backgroundQueryDbModel.BackgroundQueryId}]. Task will be set to Pending status for re-generation.", e);
                backgroundQueryDbModel.Content = null;
                backgroundQueryDbModel.Status = BackgroundQueryStatus.Pending;
                backgroundQueryDbModel.RetryCount++;
                return false;
            }
        }
    }
}
