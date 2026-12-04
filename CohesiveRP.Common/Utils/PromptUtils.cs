using CohesiveRP.Core;

namespace CohesiveRP.Common.Utils
{
    public static class PromptUtils
    {
        public static string ReplacePromptBasicPlaceholders(this string rawText, string characterName, string userName)
        {
            if(string.IsNullOrWhiteSpace(rawText))
            {
                return rawText;
            }

            // Any casing: {{char}}, {{Char}}, {{CHARACTER}}, {{User}}...
            return rawText.Trim()
                .Replace(Constants.USER_PLACEHOLDER, userName, StringComparison.OrdinalIgnoreCase)
                .Replace(Constants.CHARACTER_PLACEHOLDER, characterName, StringComparison.OrdinalIgnoreCase)
                .Replace(Constants.CHARACTER_PLACEHOLDER_VARIANT_1, characterName, StringComparison.OrdinalIgnoreCase);
        }
    }
}
