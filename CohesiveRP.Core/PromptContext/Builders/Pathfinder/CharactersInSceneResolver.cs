using CohesiveRP.Common.Serialization;
using CohesiveRP.Core.Services;
using CohesiveRP.Storage.DataAccessLayer.Chats;
using CohesiveRP.Storage.DataAccessLayer.Pathfinder.CharacterSheetInstances.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.SceneTracker.BusinessObjects.Visual;

namespace CohesiveRP.Core.PromptContext.Builders.Pathfinder
{
    /// <summary>
    /// Single place that decides which characters of the chat are in the scene for a prompt, so every builder agrees.
    /// </summary>
    public static class CharactersInSceneResolver
    {
        public const int MAX_CHARACTERS_IN_SCENE = 3;// TODO: make configurable

        public static bool AreNameEquivalent(string nameToEvaluate, string firstName, string lastName)
        {
            if (string.IsNullOrWhiteSpace(nameToEvaluate))
            {
                return false;
            }

            string inputName = nameToEvaluate.ToLowerInvariant().Trim();
            string inputFirstName = firstName?.ToLowerInvariant().Trim();
            string inputLastName = lastName?.ToLowerInvariant().Trim();

            return inputName == inputFirstName || inputName == inputLastName || inputName == $"{inputFirstName} {inputLastName}";
        }

        /// <summary>
        /// Characters of the chat that have a sheet with a first name.
        /// </summary>
        public static CharacterSheetInstance[] GetCharactersAvailableInChat(ChatDbModel chatDbModel, List<CharacterSheetInstance> characterSheetInstances)
        {
            if (chatDbModel?.CharacterIds == null || characterSheetInstances == null)
            {
                return [];
            }

            return characterSheetInstances.Where(w =>
                chatDbModel.CharacterIds.Any(a => w.CharacterId == a) &&
                w.CharacterSheet != null &&
                !string.IsNullOrWhiteSpace(w.CharacterSheet.FirstName)).ToArray();
        }

        /// <summary>
        /// The characters in the scene, in the order of the scene tracker, limited to <see cref="MAX_CHARACTERS_IN_SCENE"/>.
        /// </summary>
        public static async Task<List<CharacterSheetInstance>> ResolveAsync(IStorageService storageService, ChatDbModel chatDbModel, CharacterSheetInstance[] charactersAvailableInChat)
        {
            List<CharacterSheetInstance> orderedInstances = new();
            if (chatDbModel == null || charactersAvailableInChat == null)
            {
                return orderedInstances;
            }

            var sceneTracker = await storageService.GetSceneTrackerAsync(chatDbModel.ChatId);
            if (sceneTracker != null && !string.IsNullOrWhiteSpace(sceneTracker.Content))
            {
                var sceneTrackerModel = JsonCommonSerializer.DeserializeFromString<VisualSceneTracker>(sceneTracker.Content);

                if (sceneTrackerModel?.CharactersAnalysis != null && sceneTrackerModel.CharactersAnalysis.Length > 0)
                {
                    AddInOrder(orderedInstances, sceneTrackerModel.CharactersAnalysis.Select(s => s.Name), charactersAvailableInChat);
                }
            } else
            {
                // TODO: we're using the characterRolls here. Probably not the best way to handle this. The sceneTracker limits the amount whereas the checkRolls does not.
                var characterRolls = await storageService.GetChatCharactersRollsByChatIdAsync(chatDbModel.ChatId);
                if (characterRolls?.CharacterNamesInScene != null && characterRolls.CharacterNamesInScene.Count > 0)
                {
                    AddInOrder(orderedInstances, characterRolls.CharacterNamesInScene, charactersAvailableInChat);
                }
            }

            // The tracker may name one character twice (first name, then full name), which must not use two of the slots
            return orderedInstances.DistinctBy(d => d.CharacterSheetInstanceId).Take(MAX_CHARACTERS_IN_SCENE).ToList();
        }

        private static void AddInOrder(List<CharacterSheetInstance> orderedInstances, IEnumerable<string> namesInScene, CharacterSheetInstance[] charactersAvailableInChat)
        {
            foreach (string nameInScene in namesInScene)
            {
                var selection = charactersAvailableInChat.FirstOrDefault(f => AreNameEquivalent(nameInScene, f.CharacterSheet.FirstName, f.CharacterSheet.LastName));
                if (selection != null)
                {
                    orderedInstances.Add(selection);
                }
            }
        }
    }
}
