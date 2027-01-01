namespace CohesiveRP.Core.Services.LLMApiProvider.KoboldCpp
{
    public interface IBannedStringsProvider
    {
        string[] GetBannedStrings();
    }
}
