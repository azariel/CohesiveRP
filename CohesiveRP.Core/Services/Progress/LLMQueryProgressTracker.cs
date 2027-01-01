using System.Collections.Concurrent;
using CohesiveRP.Common.BusinessObjects;
using CohesiveRP.Common.Diagnostics;
using CohesiveRP.Storage.DataAccessLayer.AIQueries;
using CohesiveRP.Storage.DataAccessLayer.BackgroundQueries.BusinessObjects;
using CohesiveRP.Storage.DataAccessLayer.Settings.LLMProviders;

namespace CohesiveRP.Core.Services.Progress
{
    /// <summary>
    /// Estimates the progress of the running LLM queries. Kept in memory: it is purely informative, so a restart
    /// only loses the history used to estimate. Every method swallows and logs its errors: a failure here must never
    /// affect a generation.
    /// Inference servers don't report prompt processing over their API, hence the estimate based on previous queries.
    /// Lengths are in characters: only ratios are needed, so no tokenizer is involved.
    /// </summary>
    public class LLMQueryProgressTracker : ILLMQueryProgressTracker
    {
        // TODO: expose in GlobalSettings
        private const int MAX_SAMPLES_PER_KIND = 10;

        private readonly IStorageService storageService;
        private readonly ConcurrentDictionary<string, RunningQuery> runningQueries = new();
        private readonly ConcurrentDictionary<string, Sample[]> samplesPerKind = new();

        private class RunningQuery
        {
            public string Kind;
            public bool IsStreaming;
            public int PromptLength;
            public int? UsualReplyLength;
            public long StartedAtMs;
            public long? FirstChunkAtMs;
            public int GeneratedLength;
        }

        private record Sample(double PromptMsPerChar, int GeneratedLength);

        public LLMQueryProgressTracker(IStorageService storageService)
        {
            this.storageService = storageService;
        }

        public async Task StartAsync(BackgroundQueryDbModel backgroundQuery, LLMProviderConfig provider, int promptLength)
        {
            try
            {
                // Queries of the same tags on the same server behave alike (prompt shape, cache reuse, reply size)
                string kind = $"{provider.ProviderConfigId}:{string.Join("_", backgroundQuery.Tags)}";

                int? usualReplyLength = null;
                if (backgroundQuery.Tags.Contains(BackgroundQuerySystemTags.main.ToString()))
                    usualReplyLength = await GetUsualChatReplyLengthAsync(backgroundQuery.ChatId);

                usualReplyLength ??= Median(GetSamples(kind).Select(s => (double)s.GeneratedLength));

                runningQueries[backgroundQuery.BackgroundQueryId] = new RunningQuery
                {
                    Kind = kind,
                    IsStreaming = provider.Stream,
                    PromptLength = promptLength,
                    UsualReplyLength = usualReplyLength,
                    StartedAtMs = Environment.TickCount64,
                };
            } catch (Exception e)
            {
                LoggingManager.LogToFile("6c0b1f0e-2f55-4f0a-9d3e-7a1c5b8e2d41", "Couldn't start tracking the progress of an LLM query. Ignoring.", e);
            }
        }

        public void AddGenerated(string backgroundQueryId, string chunk)
        {
            try
            {
                if (string.IsNullOrEmpty(chunk) || !runningQueries.TryGetValue(backgroundQueryId, out RunningQuery query))
                    return;

                query.FirstChunkAtMs ??= Environment.TickCount64;
                query.GeneratedLength += chunk.Length;
            } catch (Exception e)
            {
                LoggingManager.LogToFile("b2d7a9c4-81e3-4c6b-a5f0-3e9d1c74b608", "Couldn't update the progress of an LLM query. Ignoring.", e);
            }
        }

        public void Stop(string backgroundQueryId, bool succeeded)
        {
            try
            {
                if (!runningQueries.TryRemove(backgroundQueryId, out RunningQuery query))
                    return;

                if (!succeeded || query.FirstChunkAtMs == null || query.PromptLength <= 0)
                    return;

                var sample = new Sample((double)(query.FirstChunkAtMs.Value - query.StartedAtMs) / query.PromptLength, query.GeneratedLength);
                samplesPerKind.AddOrUpdate(query.Kind, [sample], (_, samples) => [.. samples.TakeLast(MAX_SAMPLES_PER_KIND - 1), sample]);
            } catch (Exception e)
            {
                LoggingManager.LogToFile("e41f8b27-5a9c-4d13-b7e2-0c6a93d5f18e", "Couldn't stop tracking the progress of an LLM query. Ignoring.", e);
            }
        }

        public LLMQueryProgress Get(string backgroundQueryId)
        {
            try
            {
                if (string.IsNullOrEmpty(backgroundQueryId) || !runningQueries.TryGetValue(backgroundQueryId, out RunningQuery query))
                    return null;

                long elapsedMs = Environment.TickCount64 - query.StartedAtMs;
                var progress = new LLMQueryProgress { ElapsedMs = elapsedMs };

                if (!query.IsStreaming)
                {
                    progress.Phase = LLMQueryProgress.PHASE_WAITING;
                } else if (query.FirstChunkAtMs == null)
                {
                    progress.Phase = LLMQueryProgress.PHASE_PROMPT;

                    double[] rates = GetSamples(query.Kind).Select(s => s.PromptMsPerChar).Order().ToArray();
                    if (rates.Length > 0)
                        progress.Percent = ToPercent(elapsedMs, rates[rates.Length / 2] * query.PromptLength);
                } else
                {
                    progress.Phase = LLMQueryProgress.PHASE_GENERATION;

                    if (query.UsualReplyLength != null)
                        progress.Percent = ToPercent(query.GeneratedLength, query.UsualReplyLength.Value);
                }

                return progress;
            } catch (Exception e)
            {
                LoggingManager.LogToFile("9a3e5c10-d6b4-4f87-8c29-1b7f0e42a6d5", "Couldn't compute the progress of an LLM query. Ignoring.", e);
                return null;
            }
        }

        // 100% is never reported: the query leaving the running state is what tells it's done.
        private static int ToPercent(double value, double total) => total <= 0 ? 99 : (int)Math.Clamp(value * 100 / total, 1, 99);

        private Sample[] GetSamples(string kind) => samplesPerKind.TryGetValue(kind, out Sample[] samples) ? samples : [];

        private static int? Median(IEnumerable<double> values)
        {
            double[] sorted = values.Order().ToArray();
            return sorted.Length == 0 ? null : (int)sorted[sorted.Length / 2];
        }

        private async Task<int?> GetUsualChatReplyLengthAsync(string chatId)
        {
            var hotMessages = await storageService.GetAllHotMessagesAsync(chatId);
            if (hotMessages?.Messages == null)
                return null;

            // The greeting comes from the character card, not from the model
            var messages = hotMessages.Messages.OrderBy(o => o.CreatedAtUtc).Skip(hotMessages.NbColdMessages > 0 ? 0 : 1);

            return Median(messages
                .Where(w => w.SourceType == MessageSourceType.AI)
                .Select(s => (double)((s.Content?.Length ?? 0) + (s.ThinkingContent?.Length ?? 0)))
                .Where(length => length > 0));
        }
    }
}
