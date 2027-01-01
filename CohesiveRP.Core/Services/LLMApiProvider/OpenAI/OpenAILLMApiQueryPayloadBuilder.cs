using System.Text;
using System.Text.Json;
using CohesiveRP.Common.Serialization;
using CohesiveRP.Core.PromptContext.Abstractions;
using CohesiveRP.Core.Services.LLMApiProvider.OpenAI.BusinessObjects.Request;
using CohesiveRP.Storage.DataAccessLayer.Settings.LLMProviders;

namespace CohesiveRP.Core.Services.LLMApiProvider.OpenAI
{
    public class OpenAILLMApiQueryPayloadBuilder : ILLMApiQueryPayloadBuilder
    {
        private OpenAIChatCompletionMessage[] ConvertPromptMessagesToOpenAICompatiblePromptMessages(IPromptMessage[] messages)
        {
            if (messages == null)
            {
                return null;
            }

            return messages.Select(s => new OpenAIChatCompletionMessage
            {
                Role = s.Role,
                Content = s.Content,
            }).ToArray();
        }

        // Extension point for servers that accept additional request fields
        protected virtual OpenAIChatCompletionRequestDto CreateRequestDto(IPromptContext promptContext, string presetTag) => new();

        public string BuildPayload(IPromptContext promptContext, LLMProviderConfig providerConfig, string presetTag = null)
        {
            OpenAIChatCompletionRequestDto requestDto = CreateRequestDto(promptContext, presetTag);
            requestDto.Model = providerConfig.Model;
            requestDto.Messages = ConvertPromptMessagesToOpenAICompatiblePromptMessages(promptContext.Messages);
            requestDto.Stream = providerConfig.Stream;
            requestDto.MaxTokens = promptContext.MaxTokensToGenerate ?? 2048;
            requestDto.Temperature = providerConfig.SamplingSettings.Temperature;
            requestDto.MinP = providerConfig.SamplingSettings.MinP;
            requestDto.DryMultiplier = providerConfig.SamplingSettings.DryMultiplier;
            requestDto.DryBase = providerConfig.SamplingSettings.DryBase;
            requestDto.DryAllowedLength = providerConfig.SamplingSettings.DryAllowedLength;
            requestDto.DrySequenceBreakers = providerConfig.SamplingSettings.DrySequenceBreakers;
            requestDto.XTCProbability = providerConfig.SamplingSettings.XTCProbability;
            requestDto.XTCTreshold = providerConfig.SamplingSettings.XTCTreshold;
            requestDto.AdaptivePTarget = providerConfig.SamplingSettings.AdaptivePTarget;
            requestDto.AdaptivePDecay = providerConfig.SamplingSettings.AdaptivePDecay;
            requestDto.TopP = providerConfig.SamplingSettings.TopP;
            requestDto.TopK = providerConfig.SamplingSettings.TopK;
            //requestDto.PresencePenalty = providerConfig.SamplingSettings.PresencePenalty;
            //requestDto.FrequencyPenalty = providerConfig.SamplingSettings.FrequencyPenalty;
            //requestDto.Stop = providerConfig.SamplingSettings.StopSequences;

            // Enforce specific JSON structure when required
            if (promptContext.JsonSchemaDocument is JsonElement schema)
            {
                requestDto.ResponseFormat = new OpenAIRequestedResponseFormat
                {
                    JsonSchema = new OpenAIJsonSchema
                    {
                        Name = promptContext.JsonSchemaName ?? "response",
                        Strict = true,
                        Schema = schema
                    }
                };
            }

            var serializedModel = JsonCommonSerializer.SerializeToString(requestDto);
            return serializedModel;
        }

        public string TryGetPayloadAsSimpleString(string serializedContext)
        {
            try
            {
                OpenAIChatCompletionRequestDto model = JsonCommonSerializer.DeserializeFromString<OpenAIChatCompletionRequestDto>(serializedContext);

                if (model == null || model.Messages.Length <= 0)
                {
                    return serializedContext;
                }

                StringBuilder str = new();
                foreach (var message in model.Messages)
                {
                    str.AppendLine($"Role: {message.Role}{Environment.NewLine}Content: {message.Content}{Environment.NewLine}");
                }

                return str.ToString();

            } catch (Exception e)
            {
                return serializedContext;
            }
        }
    }
}
