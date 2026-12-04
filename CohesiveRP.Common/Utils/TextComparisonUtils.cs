using System.Text;

namespace CohesiveRP.Common.Utils
{
    /// <summary>
    /// Utilitary around text comparison operations.
    /// </summary>
    public static class TextComparisonUtils
    {
        // Characters used to mark thoughts and speech (asterisks, straight and typographic double quotes), and stray backticks
        private static readonly HashSet<char> markupCharacters = new() { '*', '`', '"', '“', '”', '„', '‟', '«', '»' };

        /// <summary>
        /// True when both texts hold the same chars in the same order once the markup chars (defined in markupCharacters such as asterisks, double quotes) and all whitespace are ignored.
        /// Ignoring whitespace as well makes the check immune to spaces added or removed around the markup, while a changed, dropped or added word still fails it.
        /// </summary>
        public static bool AreEqualIgnoringMarkup(string stringAToCompare, string stringBToCompare, StringComparison stringComparison = StringComparison.Ordinal)
        {
            return string.Equals(StripMarkupAndWhitespace(stringAToCompare), StripMarkupAndWhitespace(stringBToCompare), stringComparison);
        }

        /// <summary>
        /// Describes where two texts stop matching (markup and whitespace ignored), so a rejection can be diagnosed from a log.
        /// </summary>
        public static string DescribeFirstDifference(string stringA, string stringB)
        {
            string a = StripMarkupAndWhitespace(stringA);
            string b = StripMarkupAndWhitespace(stringB);
            int index = 0;
            while (index < a.Length && index < b.Length && a[index] == b[index])
            {
                index++;
            }

            string Around(string text) => text.Substring(Math.Max(0, index - 20), Math.Min(text.Length - Math.Max(0, index - 20), 60));
            return $"Source length {a.Length}, output length {b.Length}. First difference at {index}: source [{Around(a)}] output [{Around(b)}].";
        }

        private static string StripMarkupAndWhitespace(string text)
        {
            // Note: we'll want to trim whitespaces
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var outText = new StringBuilder(text.Length);
            foreach (char character in text)
            {
                // Skip whitespace or markup characters in string as we want to remove them
                if (char.IsWhiteSpace(character) || markupCharacters.Contains(character))
                {
                    continue;
                }

                outText.Append(character);
            }

            return outText.ToString();
        }
    }
}
