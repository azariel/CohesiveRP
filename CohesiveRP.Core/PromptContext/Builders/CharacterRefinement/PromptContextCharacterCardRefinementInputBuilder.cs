using System.Text.RegularExpressions;
using CohesiveRP.Core.LLMProviderProcessors.CharacterRefinement;
using CohesiveRP.Core.PromptContext.Abstractions;
using CohesiveRP.Core.Services;
using CohesiveRP.Storage.DataAccessLayer.ChatCompletionPresets.BusinessObjects.Format;

namespace CohesiveRP.Core.PromptContext.Builders.CharacterRefinement
{
    /// <summary>
    /// Renders the character field to refine. The element format wraps it: {{input}} is replaced by the text, {{description}} and {{scenario}} by those character fields (the scenario stays blank when it was inferred from the description).
    /// </summary>
    public class PromptContextCharacterCardRefinementInputBuilder : IPromptContextElementBuilder
    {
        private static readonly Regex PlaceholdersRegex = new(@"\{\{(input|description|scenario)\}\}", RegexOptions.Compiled);
        // An input section left empty after the substitution. Sent as is, a model asks for the missing text instead of doing its job.
        private static readonly Regex EmptySectionsRegex = new(@"<(Card_Text|Character_Description|Character_Scenario|Current_Personality)>\s*</\1>\s*", RegexOptions.Compiled);
        private readonly IStorageService storageService;
        private readonly PromptContextFormatElement promptContextFormatElement;
        private readonly string refinementQueryId;

        public PromptContextCharacterCardRefinementInputBuilder(IStorageService storageService, PromptContextFormatElement promptContextFormatElement, string refinementQueryId)
        {
            this.storageService = storageService;
            this.promptContextFormatElement = promptContextFormatElement;
            this.refinementQueryId = refinementQueryId;
        }

        public async Task<(string, IShareableContextLink)> BuildAsync()
        {
            var link = new ShareableContextLink { LinkedBuilder = this };
            if (string.IsNullOrWhiteSpace(refinementQueryId))
            {
                return ("", link);
            }

            var query = (await storageService.GetCharacterCardRefinementQueriesAsync(f => f.CharacterCardRefinementQueryId == refinementQueryId))?.FirstOrDefault();
            var character = query == null ? null : await storageService.GetCharacterByIdAsync(query.CharacterId);
            if (character == null || !CharacterCardRefinementFields.TryGetTaskTag(query, out var taskTag))
            {
                return ("", link);
            }

            string input = CharacterCardRefinementFields.GetText(character, query, taskTag) ?? "";
            string format = promptContextFormatElement?.Options?.Format;

            // No macro injection: the card text must reach the LLM untouched. One pass, so a placeholder written inside a card field stays as is.
            string result = string.IsNullOrEmpty(format) ? input : PlaceholdersRegex.Replace(format, m => m.Groups[1].Value switch
            {
                "description" => character.Description ?? "",
                "scenario" => query.Metadata == CharacterCardRefinementFields.SCENARIO_INFERRED_METADATA ? "" : character.Scenario ?? "",
                _ => input,
            });

            result = EmptySectionsRegex.Replace(result, "").Trim();
            return ($"{result}{Environment.NewLine}", link);
        }
    }
}
