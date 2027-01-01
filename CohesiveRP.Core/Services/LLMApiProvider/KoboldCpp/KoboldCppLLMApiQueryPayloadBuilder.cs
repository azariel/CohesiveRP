using CohesiveRP.Common.Diagnostics;
using CohesiveRP.Core.PromptContext.Abstractions;
using CohesiveRP.Core.Services.LLMApiProvider.OpenAI;
using CohesiveRP.Core.Services.LLMApiProvider.OpenAI.BusinessObjects.Request;
using CohesiveRP.Storage.QueryModels.Chat;

namespace CohesiveRP.Core.Services.LLMApiProvider.KoboldCpp
{
    /// <summary>
    /// OpenAI-compatible payload plus the KoboldCpp anti-slop list.
    /// </summary>
    public class KoboldCppLLMApiQueryPayloadBuilder : OpenAILLMApiQueryPayloadBuilder
    {
        // KoboldCpp silently drops the entries past this count
        private const int MAX_BANNED_STRINGS = 768;
        private readonly IBannedStringsProvider bannedStringsProvider;

        public KoboldCppLLMApiQueryPayloadBuilder(IBannedStringsProvider bannedStringsProvider)
        {
            this.bannedStringsProvider = bannedStringsProvider;
        }

        protected override OpenAIChatCompletionRequestDto CreateRequestDto(IPromptContext promptContext, string presetTag)
        {
            // Main reply only. Never with a JSON schema: the anti-slop rewind doesn't restore the grammar state.
            if (presetTag != ChatCompletionPresetType.Main.ToString() || promptContext.JsonSchemaDocument.HasValue)
                return base.CreateRequestDto(promptContext, presetTag);

            return new KoboldCppChatCompletionRequestDto
            {
                BannedStrings = AddApostropheVariants(bannedStringsProvider.GetBannedStrings()),
            };
        }

        // The model may write either apostrophe, and the reply cleanup later turns the curly one into the straight one
        private static string[] AddApostropheVariants(string[] entries)
        {
            if (entries == null || entries.Length == 0)
                return null;

            // Original entries come first, so the limit drops variants before them
            string[] bannedStrings = entries
                .Concat(entries.Select(s => s.Replace('\'', '\u2019')))
                .Concat(entries.Select(s => s.Replace('\u2019', '\'')))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (bannedStrings.Length <= MAX_BANNED_STRINGS)
                return bannedStrings;

            LoggingManager.LogToFile("7b7ba544-67c7-4136-b33d-228e778e9749", $"[{bannedStrings.Length}] banned strings exceed the KoboldCpp limit of [{MAX_BANNED_STRINGS}]. Ignoring the excess.");
            return bannedStrings.Take(MAX_BANNED_STRINGS).ToArray();
        }
    }
}
