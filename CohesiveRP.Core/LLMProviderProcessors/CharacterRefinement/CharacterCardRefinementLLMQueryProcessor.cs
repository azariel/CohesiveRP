using System.Text.RegularExpressions;
using CohesiveRP.Common.Diagnostics;
using CohesiveRP.Common.Utils;
using CohesiveRP.Common.Utils.Parsers;
using CohesiveRP.Core.PromptContext.Builders;
using CohesiveRP.Core.PromptContext.Summary;
using CohesiveRP.Core.Services;
using CohesiveRP.Storage.DataAccessLayer.AIQueries;
using CohesiveRP.Storage.DataAccessLayer.BackgroundQueries.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.CharacterCardsRefinements;
using CohesiveRP.Storage.DataAccessLayer.CharacterCardsRefinements.BusinessObjects;

namespace CohesiveRP.Core.LLMProviderProcessors.CharacterRefinement
{
    /// <summary>
    /// Refines one character card field against the LLM. A single processor serves every CharacterCardRefinementTaskTag: the tag selects the field, the preset and the validation.
    /// </summary>
    public class CharacterCardRefinementLLMQueryProcessor : ICharacterCardRefinementLLMQueryProcessor
    {
        private const int MAX_VALIDATION_ATTEMPTS = 3;
        private const int MAX_PERSONALITY_LENGTH = 200;
        private const int MAX_CONCISE_DESCRIPTION_LENGTH = 160;
        private const int MIN_PERSONALITY_SEPARATORS = 3;
        private const int LLM_QUERY_TIMEOUT_MS = 1800000;
        private const int LOGGED_OUTPUT_LENGTH = 500;
        // Input sections of the prompt. A model may wrap its answer in them.
        private static readonly Regex InputTagsRegex = new(@"</?(Card_Text|Character_Description|Character_Scenario|Current_Personality)>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // First sentence of a text
        private static readonly Regex FirstSentenceRegex = new(@"^.+?[.!?](?=\s|$)", RegexOptions.Singleline | RegexOptions.Compiled);

        private readonly IStorageService storageService;
        private readonly IHttpLLMApiProviderService httpLLMApiProviderService;
        private readonly IPromptContextElementBuilderFactory promptContextElementBuilderFactory;

        public CharacterCardRefinementLLMQueryProcessor(IStorageService storageService, IHttpLLMApiProviderService httpLLMApiProviderService, IPromptContextElementBuilderFactory promptContextElementBuilderFactory)
        {
            this.storageService = storageService;
            this.httpLLMApiProviderService = httpLLMApiProviderService;
            this.promptContextElementBuilderFactory = promptContextElementBuilderFactory;
        }

        public async Task<CharacterCardRefinementResult> ProcessAsync(CharacterCardRefinementDbModel query)
        {
            if (!CharacterCardRefinementFields.TryGetTaskTag(query, out var taskTag))
            {
                LoggingManager.LogToFile("b6d2e8a1-47c3-4f09-9e5a-1d8c3f7b2a60", $"CharacterCardRefinement query [{query?.CharacterCardRefinementQueryId}] has no valid task tag.");
                return CharacterCardRefinementResult.Failed;
            }

            var character = await storageService.GetCharacterByIdAsync(query.CharacterId);
            string sourceText = character == null ? null : CharacterCardRefinementFields.GetText(character, query, taskTag);
            if (character == null || (string.IsNullOrWhiteSpace(sourceText) && !CharacterCardRefinementFields.CanInferFromDescription(character, taskTag)))
            {
                // Character deleted, or nothing to refine in this field (a blank scenario or personality is written from the description)
                return CharacterCardRefinementResult.Completed;
            }

            var presetType = CharacterCardRefinementFields.GetPresetType(taskTag);
            var globalSettings = await storageService.GetGlobalSettingsAsync();
            var availableProviders = globalSettings?.LLMProviders?.Where(w => w.Tags != null && w.Tags.Contains(presetType)).ToArray();
            if (availableProviders == null || availableProviders.Length <= 0)
            {
                LoggingManager.LogToFile("0a73c5f9-8b2e-4d61-a4f7-9c1e6d3b8052", $"Couldn't refine the character card. No LLM provider is configured for [{presetType}].");
                return CharacterCardRefinementResult.Failed;
            }

            // Only carries the query id to the element builders. It's never stored.
            var linkedQuery = new BackgroundQueryDbModel { LinkedId = query.CharacterCardRefinementQueryId };
            var contextBuilder = new PromptContextBuilder(presetType, promptContextElementBuilderFactory, storageService, globalSettings, linkedQuery, BackgroundQuerySystemTags.custom, true);
            var promptContext = await contextBuilder.BuildAsync(null);
            if (promptContext == null)
            {
                return CharacterCardRefinementResult.Failed;
            }

            string lastRejection = null;
            for (int attempt = 1; attempt <= MAX_VALIDATION_ATTEMPTS; attempt++)
            {
                var token = new CancellationTokenSource(LLM_QUERY_TIMEOUT_MS).Token;
                var response = await httpLLMApiProviderService.QueryApiAsync(presetType.ToString(), globalSettings.LLMProviders.ToArray(), availableProviders, promptContext, null, token);
                if (response?.Messages == null || response.Messages.Length <= 0)
                {
                    return CharacterCardRefinementResult.Retry;// No provider available (busy or unreachable), or the call failed
                }

                string output = InputTagsRegex.Replace(ChatMessageParserUtils.ParseMessage(response.Messages.Last().Content, true) ?? "", "").Trim();
                if (taskTag == CharacterCardRefinementTaskTag.ConciseDescription)
                {
                    output = NormalizeConciseDescription(output, character.Name);
                }

                if (!IsValid(taskTag, sourceText, output, out string validationError))
                {
                    string snippet = (output.Length > LOGGED_OUTPUT_LENGTH ? output[..LOGGED_OUTPUT_LENGTH] : output).ReplaceLineEndings(" ");
                    lastRejection = $"{validationError} Output: [{snippet}]";
                    continue;
                }

                return await SaveAsync(query, taskTag, sourceText, output);
            }

            // Logged once, with the last attempt only
            LoggingManager.LogToFile("d5e91b3c-6a04-4f78-b2c9-7e3a0f8d1c46", $"Character [{query.CharacterId}]: the [{taskTag}] refinement was rejected {MAX_VALIDATION_ATTEMPTS} times. Last rejection: {lastRejection}");
            return CharacterCardRefinementResult.Failed;
        }

        /// <summary>
        /// Writes the refined text, unless the user edited that field while the LLM was working.
        /// </summary>
        private async Task<CharacterCardRefinementResult> SaveAsync(CharacterCardRefinementDbModel query, CharacterCardRefinementTaskTag taskTag, string sourceText, string output)
        {
            var character = await storageService.GetCharacterByIdAsync(query.CharacterId);
            if (character == null)
            {
                return CharacterCardRefinementResult.Completed;
            }

            if (CharacterCardRefinementFields.GetText(character, query, taskTag) != sourceText)
            {
                return CharacterCardRefinementResult.Completed;
            }

            // The concise description is injected as a bare line: the name comes from the card, not from the LLM
            string value = taskTag == CharacterCardRefinementTaskTag.ConciseDescription ? $"{character.Name}: {output}" : output;
            if (!CharacterCardRefinementFields.TrySetText(character, query, taskTag, value) || !await storageService.UpdateCharacterAsync(character))
            {
                LoggingManager.LogToFile("7ab03d68-e1f5-42c9-9b84-c6d0a2e57f13", $"Character [{query.CharacterId}]: couldn't store the refined [{taskTag}].");
                return CharacterCardRefinementResult.Failed;
            }

            return CharacterCardRefinementResult.Completed;
        }

        /// <summary>
        /// Keeps the first sentence only, without the character name (it is added when saving).
        /// </summary>
        private static string NormalizeConciseDescription(string output, string characterName)
        {
            var firstSentence = FirstSentenceRegex.Match(output);
            string text = (firstSentence.Success ? firstSentence.Value : output).Trim();
            if (!string.IsNullOrWhiteSpace(characterName))
            {
                text = Regex.Replace(text, $@"^(?:{Regex.Escape(characterName.Trim())}\b|\{{\{{char\}}\}})\s*(?:,|:|-|–|—|\bis\b|\bwas\b)?\s*", "", RegexOptions.IgnoreCase).Trim();
            }

            return text;
        }

        private static bool IsValid(CharacterCardRefinementTaskTag taskTag, string sourceText, string output, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(output))
            {
                error = "The output was empty.";
                return false;
            }

            switch (taskTag)
            {
                case CharacterCardRefinementTaskTag.FirstMessage:
                case CharacterCardRefinementTaskTag.Greeting:
                    // Only the markup may change
                    if (!TextComparisonUtils.AreEqualIgnoringMarkup(ChatMessageParserUtils.ParseMessage(sourceText), output))
                    {
                        error = $"The words of the greeting changed. {TextComparisonUtils.DescribeFirstDifference(ChatMessageParserUtils.ParseMessage(sourceText), output)}";
                        return false;
                    }
                    break;
                case CharacterCardRefinementTaskTag.Personality when output.Count(c => c == ',') < MIN_PERSONALITY_SEPARATORS:
                    error = "The personality is not a comma-separated list of traits.";
                    return false;
                case CharacterCardRefinementTaskTag.Personality when output.Length > MAX_PERSONALITY_LENGTH:
                    error = $"The personality exceeded {MAX_PERSONALITY_LENGTH} characters.";
                    return false;
                case CharacterCardRefinementTaskTag.ConciseDescription when output.Length > MAX_CONCISE_DESCRIPTION_LENGTH:
                    error = $"The concise description exceeded {MAX_CONCISE_DESCRIPTION_LENGTH} characters.";
                    return false;
            }

            return true;
        }
    }
}
