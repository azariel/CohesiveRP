using CohesiveRP.Storage.DataAccessLayer.CharacterCardsRefinements;
using CohesiveRP.Storage.DataAccessLayer.CharacterCardsRefinements.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.Chats;
using CohesiveRP.Storage.QueryModels.Chat;

namespace CohesiveRP.Core.LLMProviderProcessors.CharacterRefinement
{
    /// <summary>
    /// Maps a refinement task to the character field it reads and writes, and to its preset type.
    /// </summary>
    public static class CharacterCardRefinementFields
    {
        /// <summary>
        /// Metadata of a Personality task queued while the card had no scenario: the scenario is then inferred from the description and must not feed the personality.
        /// </summary>
        public const string SCENARIO_INFERRED_METADATA = "ScenarioInferred";

        public static bool TryGetTaskTag(CharacterCardRefinementDbModel query, out CharacterCardRefinementTaskTag taskTag)
        {
            taskTag = default;
            string tag = query?.Tags?.FirstOrDefault();
            return tag != null && Enum.TryParse(tag, out taskTag);
        }

        public static ChatCompletionPresetType GetPresetType(CharacterCardRefinementTaskTag taskTag)
        {
            return taskTag switch
            {
                CharacterCardRefinementTaskTag.Scenario => ChatCompletionPresetType.CharacterCardScenarioRefinement,
                CharacterCardRefinementTaskTag.Description => ChatCompletionPresetType.CharacterCardDescriptionRefinement,
                CharacterCardRefinementTaskTag.Personality => ChatCompletionPresetType.CharacterCardPersonalityRefinement,
                CharacterCardRefinementTaskTag.ConciseDescription => ChatCompletionPresetType.CharacterCardConciseDescriptionRefinement,
                CharacterCardRefinementTaskTag.FirstMessage => ChatCompletionPresetType.CharacterCardGreetingRefinement,
                CharacterCardRefinementTaskTag.Greeting => ChatCompletionPresetType.CharacterCardGreetingRefinement,
                _ => throw new NotImplementedException($"[{taskTag}] was unhandled.")
            };
        }

        /// <summary>
        /// The text to refine. Null when the field doesn't exist (for example, an alternate greeting removed since the import).
        /// </summary>
        public static string GetText(CharacterDbModel character, CharacterCardRefinementDbModel query, CharacterCardRefinementTaskTag taskTag)
        {
            return taskTag switch
            {
                CharacterCardRefinementTaskTag.Scenario => character.Scenario,
                CharacterCardRefinementTaskTag.Description => character.Description,
                CharacterCardRefinementTaskTag.Personality => character.Personality,
                CharacterCardRefinementTaskTag.ConciseDescription => character.Description,// The refined description (Description is queued first)
                CharacterCardRefinementTaskTag.FirstMessage => character.FirstMessage,
                CharacterCardRefinementTaskTag.Greeting => TryGetGreetingIndex(character, query, out int index) ? character.AlternateGreetings[index] : null,
                _ => throw new NotImplementedException($"[{taskTag}] was unhandled.")
            };
        }

        public static bool TrySetText(CharacterDbModel character, CharacterCardRefinementDbModel query, CharacterCardRefinementTaskTag taskTag, string text)
        {
            switch (taskTag)
            {
                case CharacterCardRefinementTaskTag.Scenario:
                    character.Scenario = text;
                    return true;
                case CharacterCardRefinementTaskTag.Description:
                    character.Description = text;
                    return true;
                case CharacterCardRefinementTaskTag.Personality:
                    character.Personality = text;
                    return true;
                case CharacterCardRefinementTaskTag.ConciseDescription:
                    character.ConciseDescription = text;
                    return true;
                case CharacterCardRefinementTaskTag.FirstMessage:
                    character.FirstMessage = text;
                    return true;
                case CharacterCardRefinementTaskTag.Greeting:
                    if (!TryGetGreetingIndex(character, query, out int index))
                    {
                        return false;
                    }

                    character.AlternateGreetings[index] = text;
                    return true;
                default:
                    throw new NotImplementedException($"[{taskTag}] was unhandled.");
            }
        }

        /// <summary>
        /// The scenario and the personality can be written from the description when they are blank.
        /// </summary>
        public static bool CanInferFromDescription(CharacterDbModel character, CharacterCardRefinementTaskTag taskTag)
        {
            return (taskTag == CharacterCardRefinementTaskTag.Scenario || taskTag == CharacterCardRefinementTaskTag.Personality)
                && !string.IsNullOrWhiteSpace(character?.Description);
        }

        private static bool TryGetGreetingIndex(CharacterDbModel character, CharacterCardRefinementDbModel query, out int index)
        {
            index = -1;
            return int.TryParse(query?.Metadata, out index) && character?.AlternateGreetings != null && index >= 0 && index < character.AlternateGreetings.Count;
        }
    }
}
