using System.Text.RegularExpressions;

namespace CohesiveRP.Common.Utils.Parsers
{
    public static class ChatMessageParserUtils
    {
        public static string thinkingRegexPattern = @"(?is)<(think|thinking)>.*?</\1>";

        public static string ParseMessage(string rawMessage, bool removeThinkingSectionsIfFound = false)
        {
            string message = rawMessage;

            if (string.IsNullOrWhiteSpace(message))
                return message;

            // remove anything before (and including) </think> or </thinking>
            // handles models that emit reasoning without an opening <think> tag
            if (removeThinkingSectionsIfFound)
                message = Regex.Replace(message, @"(?is)^.*?</think(?:ing)?>", "");

            // remove <think></think> and <thinking></thinking>
            message = Regex.Replace(message, thinkingRegexPattern, "");

            // remove <message> and </message>
            message = Regex.Replace(message, @"(?i)</?message\s*>", "");

            // Remove reasoning-budget boilerplate
            message = message.Replace("(Reasoning budget exceeded)\r\nTime to respond now.", "", StringComparison.InvariantCultureIgnoreCase);

            // Normalize excessive empty lines
            // 2+ consecutive blank lines -> 1 blank line
            message = Regex.Replace(message, @"(\r?\n){3,}", Environment.NewLine + Environment.NewLine);

            // normalize quotes
            message = message
                .Replace("“", "\"")
                .Replace("”", "\"")
                .Replace("„", "\"")
                .Replace("‟", "\"")
                .Replace("’", "'")
                .Replace("‘", "'")
                .Replace("‛", "'")
                .Replace("\"*", "*")
                .Replace("*\"", "*");
                //.Replace("—", ",")
                //.Replace(" ,", ",")
                //.Replace(",", ", ")// To be used in concert with the one below, replace "test,blabla" with "test, blabla"
                //.Replace(",  ", ", ")
                //.Replace("  ,", " ,")
                //.Replace(" ,", ",")
                //.Replace(",,", ",")
                //.Replace(",.", ".");

            // convert double single-quotes to double quotes
            message = Regex.Replace(message, @"''", "\"");

            // replace <p>...</p> (and any stray trailing period like </p>.) with bold text
            // Note: Markdown bold requires no leading/trailing spaces inside **...**
            message = Regex.Replace(
                message,
                @"(?is)<p\b[^>]*>\s*(.*?)\s*</p>\.?",
                match =>
                {
                    string innerText = match.Groups[1].Value;
                    return string.IsNullOrWhiteSpace(innerText) ? string.Empty : $"{innerText}";
                });

            // replace *** with ** (runs after <p> conversion in case inner text already had *)
            message = Regex.Replace(message, @"\*{3,}", "**");

            // remove spaces before commas
            message = Regex.Replace(message, @"[ \t]+(?=,)", "");

            // collapse any run of commas, even if separated by spaces
            message = Regex.Replace(message, @",(?:[ \t]*,)+", ",");

            // drop a comma before a period (but not before ".NET" or ".5")
            message = Regex.Replace(message, @",[ \t]*(?=\.(?!\w))", "");

            // add a missing space after a comma, only when a letter follows
            message = Regex.Replace(message, @",(?=\p{L})", ", ");

            // replace *** with **
            //message = Regex.Replace(message, @"\*{3}", "**");

            message = Regex.Replace(message, @"(\r?\n){3,}", Environment.NewLine + Environment.NewLine);
            // TODO: add regexes as needed, could also most likely allow custom regexes (from globalSettings, passed in params)

            return message;
        }

        public static string ParseThinking(string content)
        {
            var result = string.Concat(Regex.Matches(content, thinkingRegexPattern).Cast<Match>().Select(m => m.Value));
            return result;
        }
    }
}