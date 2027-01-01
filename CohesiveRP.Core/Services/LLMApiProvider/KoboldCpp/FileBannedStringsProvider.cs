using System.Text.Json;
using CohesiveRP.Common.Diagnostics;

namespace CohesiveRP.Core.Services.LLMApiProvider.KoboldCpp
{
    /// <summary>
    /// Reads one quoted (JSON) string per line, so leading spaces stay explicit.
    /// Reads the file on every call, so edits apply without a restart.
    /// </summary>
    public class FileBannedStringsProvider : IBannedStringsProvider
    {
        public string[] GetBannedStrings()
        {
            if (!File.Exists(CoreConstants.BANNED_STRINGS_FILE_PATH))
                return [];

            string[] lines;
            try
            {
                lines = File.ReadAllLines(CoreConstants.BANNED_STRINGS_FILE_PATH);
            } catch (Exception e)
            {
                LoggingManager.LogToFile("0313dc95-342c-46db-871a-6c5e766ddf19", $"Couldn't read [{CoreConstants.BANNED_STRINGS_FILE_PATH}]. Ignoring the banned strings.", e);
                return [];
            }

            List<string> bannedStrings = new();
            List<int> invalidLineNumbers = new();
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim().TrimEnd(',');
                if (line.Length == 0)
                    continue;

                // A blank entry would make KoboldCpp ban every token that contains a space
                string bannedString = ParseQuotedString(line);
                if (string.IsNullOrWhiteSpace(bannedString))
                    invalidLineNumbers.Add(i + 1);
                else
                    bannedStrings.Add(bannedString);
            }

            if (invalidLineNumbers.Count > 0)
                LoggingManager.LogToFile("0be920d2-07fa-4bda-98ef-ca19f5d556a1", $"Skipped invalid lines [{string.Join(", ", invalidLineNumbers)}] of [{CoreConstants.BANNED_STRINGS_FILE_PATH}].");

            return bannedStrings.ToArray();
        }

        private static string ParseQuotedString(string line)
        {
            try
            {
                return JsonSerializer.Deserialize<string>(line);
            } catch (JsonException)
            {
                return null;
            }
        }
    }
}
