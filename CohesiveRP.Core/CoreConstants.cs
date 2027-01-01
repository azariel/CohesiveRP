namespace CohesiveRP.Core
{
    public static class CoreConstants
    {
        public const string WORKFLOW_GENERATE_SOURCE_AVATAR = "Workflows/CohesiveRP-MainAvatarGenerator-v1.1.json";
        public static string WORKFLOW_GENERATE_EXPRESSION_AVATAR = "Workflows/CohesiveRP-AvatarVariantsGenerator-v1.1.json";

        // Relative to the backend working directory. TODO: expose in the settings.
        public const string BANNED_STRINGS_FILE_PATH = "banned_strings.txt";
    }
}
