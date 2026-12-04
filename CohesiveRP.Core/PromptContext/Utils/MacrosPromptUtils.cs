namespace CohesiveRP.Core.PromptContext.Utils
{

    /// <summary>
    /// Handles the following macros:
    /// {{user}} => Replaces with the user's name.
    /// {{char}} and {{character}} => Replaces with the character's name (first one tied to the chat).
    /// Placeholders are matched in any casing.
    /// TODO
    /// {{// this is a comment }}
    /// {{ random:optionA:optionB:optionC:optionD }}
    /// {{setvar::roleplay::immersive reality}}    or     {{setvar::userfix::Very important that Celia must NEVER...}}
    /// {{roll: d20}}
    /// </summary>
    public static class MacrosPromptUtils
    {
        public static string InjectMacros(this string rawText, string userName = null, string characterName = null)
        {
            string outputText = rawText;

            if(string.IsNullOrWhiteSpace(rawText))
            {
                return outputText;
            }

            if(!string.IsNullOrWhiteSpace(userName))
            {
                outputText = outputText.Replace(Constants.USER_PLACEHOLDER, userName, StringComparison.OrdinalIgnoreCase);
            }

            if(!string.IsNullOrWhiteSpace(characterName))
            {
                outputText = outputText.Replace(Constants.CHARACTER_PLACEHOLDER, characterName, StringComparison.OrdinalIgnoreCase);
                outputText = outputText.Replace(Constants.CHARACTER_PLACEHOLDER_VARIANT_1, characterName, StringComparison.OrdinalIgnoreCase);
            }

            return outputText;
        }
    }
}
