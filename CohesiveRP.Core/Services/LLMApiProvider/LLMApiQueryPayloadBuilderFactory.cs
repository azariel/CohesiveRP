using CohesiveRP.Core.Services.LLMApiProvider.KoboldCpp;
using CohesiveRP.Core.Services.LLMApiProvider.OpenAI;
using CohesiveRP.Storage.DataAccessLayer.Settings.LLMProviders;

namespace CohesiveRP.Core.Services.LLMApiProvider
{
    public class LLMApiQueryPayloadBuilderFactory : ILLMApiQueryPayloadBuilderFactory
    {
        private readonly IBannedStringsProvider bannedStringsProvider;

        public LLMApiQueryPayloadBuilderFactory(IBannedStringsProvider bannedStringsProvider)
        {
            this.bannedStringsProvider = bannedStringsProvider;
        }

        public ILLMApiQueryPayloadBuilder Create(LLMProviderType type)
        {
            switch (type)
            {
                case LLMProviderType.OpenAICustom:
                    return new OpenAILLMApiQueryPayloadBuilder();
                case LLMProviderType.KoboldCpp:
                    return new KoboldCppLLMApiQueryPayloadBuilder(bannedStringsProvider);
                default:
                    throw new Exception($"Unhandled type [{type}].");
            }
        }
    }
}
