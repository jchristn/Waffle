namespace Waffle.Benchmarks
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Benchmarks.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Performance;
    using Waffle.Subjects;

    /// <summary>
    /// Runs a public benchmark through the same requests, retries and limits as an evaluation. Its results are separate from Waffle's own scores. Thread
    /// safe.
    /// </summary>
    public sealed class BenchmarkRunner
    {
        /// <summary>
        /// Run a benchmark.
        /// </summary>
        /// <param name="request">Request. Not null.</param>
        /// <param name="progress">Called after each item and each retry, or null.</param>
        /// <param name="token">Cancellation token. A canceled run returns what it has, marked incomplete.</param>
        /// <returns>Result.</returns>
        /// <exception cref="WaffleConfigurationException">The request lacks something.</exception>
        /// <exception cref="WaffleException">The data is missing, or the journal belongs to another run.</exception>
        public async Task<BenchmarkResult> RunAsync(BenchmarkRequest request, IProgress<BenchmarkProgress>? progress, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            BenchmarkDefinition benchmark = Guard.Required(request.Benchmark, nameof(request.Benchmark));
            ISubject subject = Guard.Required(request.Subject, nameof(request.Subject));
            int shots = request.Shots ?? benchmark.DefaultShots;
            if (shots > 0 && benchmark.DefaultShots < 1) throw new WaffleConfigurationException(benchmark.Id + " has no worked examples.");
            IBenchmarkTask task = TaskOf(benchmark);
            List<BenchmarkFile> files = new List<BenchmarkFile>();
            List<BenchmarkItem> items = await LoadAsync(task, benchmark, request.DataDirectory, request.DatasetFile, shots, files, token).ConfigureAwait(false);
            int? sample = request.All ? null : request.Sample ?? benchmark.DefaultSample;
            if (sample != null && sample < items.Count) items = BenchmarkSampler.Draw(items, sample.Value, request.SampleSeed);
            else sample = null;

            BenchmarkResult result = new BenchmarkResult
            {
                Benchmark = benchmark.Id,
                Files = files,
                Model = subject.Info.Model,
                Provider = subject.Info.Provider,
                Endpoint = request.RedactEndpoint ? null : subject.Info.Endpoint,
                Planned = items.Count,
                Settings = new BenchmarkSettings { Sample = sample, SampleSeed = sample == null ? null : request.SampleSeed, Shots = shots, Sampling = request.Sampling, Concurrency = request.Concurrency, MaxRetries = request.MaxRetries }
            };
            RunBudget budget = new RunBudget(request.MaxTotalTokens, null, null);
            RequestGateway gateway = new RequestGateway(subject, new RateLimiter(request.RequestsPerMinute), budget, request.MaxRetries, request.RetryBaseDelayMs);
            Dictionary<string, BenchmarkItemResult> kept = new Dictionary<string, BenchmarkItemResult>(StringComparer.Ordinal);
            HashSet<string> failed = new HashSet<string>(StringComparer.Ordinal);
            BenchmarkJournal? journal = String.IsNullOrWhiteSpace(request.JournalPath) ? null : await BenchmarkJournal.OpenAsync(request.JournalPath, Key(result), kept, failed, token).ConfigureAwait(false);
            using (journal)
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                ConcurrentDictionary<string, BenchmarkItemResult> done = new ConcurrentDictionary<string, BenchmarkItemResult>(StringComparer.Ordinal);
                foreach (BenchmarkItem item in items)
                {
                    BenchmarkItemResult? earlier;
                    if (!kept.TryGetValue(item.Id, out earlier)) continue;
                    // Replies of an earlier run are scored again, so that a journal never keeps an old score.
                    if (earlier.Response != null) task.Score(item, earlier.Response, earlier);
                    done[item.Id] = earlier;
                }
                int failures = 0;
                string? reason = null;
                object shown = new object();
                void Report(string? message)
                {
                    if (progress == null) return;
                    lock (shown) progress.Report(new BenchmarkProgress { Done = done.Count, Total = items.Count, Correct = done.Values.Count(d => d.Correct), Errors = done.Values.Count(d => d.Error != null), Message = message });
                }

                gateway.OnRetry = Report;
                gateway.OnBudgetExceeded = () =>
                {
                    Interlocked.CompareExchange(ref reason, "The token limit was reached.", null);
                    stop.Cancel();
                };
                ContextWindowFinding? window = items.TrueForAll(i => done.ContainsKey(i.Id)) ? null : await WindowAsync(subject, stop.Token).ConfigureAwait(false);
                Report(done.IsEmpty ? null : "continued from the journal");
                try
                {
                    await Parallel.ForEachAsync(items.Where(i => !done.ContainsKey(i.Id)).ToList(), new ParallelOptions { MaxDegreeOfParallelism = request.Concurrency, CancellationToken = stop.Token }, async (item, t) =>
                    {
                        BenchmarkItemResult one = await AskAsync(gateway, task, benchmark, item, request.Sampling, window, t).ConfigureAwait(false);
                        done[item.Id] = one;
                        if (journal != null) await journal.AddAsync(one).ConfigureAwait(false);
                        int inRow = 0;
                        if (one.Error == null) Interlocked.Exchange(ref failures, 0);
                        else inRow = Interlocked.Increment(ref failures);
                        Report(null);
                        if (request.StopAfterFailures < 1 || inRow < request.StopAfterFailures) return;
                        Interlocked.CompareExchange(ref reason, inRow.ToString(CultureInfo.InvariantCulture) + " items failed in a row. The last error: " + one.Error, null);
                        await stop.CancelAsync().ConfigureAwait(false);
                    }).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    reason ??= "The run was canceled.";
                }
                result.StopReason = reason;
                result.Repeated = done.Values.Count(d => d.Error == null && failed.Contains(d.Id));
                result.Items = items.Where(i => done.ContainsKey(i.Id)).Select(i => done[i.Id]).ToList();
            }
            result.ServedModel = gateway.ServedModel ?? subject.Info.ServedModel;
            result.EndedUtc = DateTime.UtcNow;
            await DescribeAsync(result, subject, token).ConfigureAwait(false);
            Summarize(result, task);
            return result;
        }

        /// <summary>
        /// Score the replies of a result again, for example after a scoring rule was corrected. Nothing is sent to a model.
        /// </summary>
        /// <param name="result">Result, which is changed. Not null.</param>
        /// <param name="benchmark">Definition of its benchmark. Not null.</param>
        /// <param name="dataDirectory">Folder with the downloaded files, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="WaffleException">The data is missing or another revision, or the benchmark keeps no replies.</exception>
        public async Task RescoreAsync(BenchmarkResult result, BenchmarkDefinition benchmark, string? dataDirectory, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(result);
            ArgumentNullException.ThrowIfNull(benchmark);
            if (benchmark.Confidential) throw new WaffleException("Results of " + benchmark.Id + " keep no replies, so they cannot be scored again.");
            if (!String.Equals(result.Benchmark, benchmark.Id, StringComparison.Ordinal)) throw new WaffleException("The result is of " + result.Benchmark + ", not of " + benchmark.Id + ".");
            IBenchmarkTask task = TaskOf(benchmark);
            List<BenchmarkFile> files = new List<BenchmarkFile>();
            Dictionary<string, BenchmarkItem> items = (await LoadAsync(task, benchmark, dataDirectory, null, result.Settings.Shots, files, token).ConfigureAwait(false)).ToDictionary(i => i.Id, StringComparer.Ordinal);
            foreach (BenchmarkItemResult one in result.Items.Where(i => i.Response != null))
            {
                BenchmarkItem? item;
                if (!items.TryGetValue(one.Id, out item)) throw new WaffleException("The data has no item " + one.Id + ". The result was made with another revision.");
                task.Score(item, one.Response!, one);
            }
            result.Files = files;
            Summarize(result, task);
        }

        private static async Task<BenchmarkItemResult> AskAsync(RequestGateway gateway, IBenchmarkTask task, BenchmarkDefinition benchmark, BenchmarkItem item, SamplingSettings sampling, ContextWindowFinding? window, CancellationToken token)
        {
            BenchmarkItemResult ret = new BenchmarkItemResult { Id = item.Id, Category = item.Category };
            long prompt = PromptTokens.Estimate(item.Prompt) + item.Tools.Sum(d => PromptTokens.Estimate(d.Name) + PromptTokens.Estimate(d.Description) + PromptTokens.Estimate(d.ParametersSchemaJson));
            if (window != null && (ret.LeftOut = WindowFit.Reason(prompt, window, sampling.MaxTokens)) != null) return ret;
            long start = Stopwatch.GetTimestamp();
            try
            {
                SubjectRequest request = new SubjectRequest { Messages = new List<ChatMessage> { new ChatMessage { Role = MessageRoleEnum.User, Content = item.Prompt } }, Tools = item.Tools.ToList(), Sampling = sampling };
                SubjectResponse response = await gateway.SendAsync(request, new TrialCounters(), token).ConfigureAwait(false);
                ret.InputTokens = response.Usage?.InputTokens;
                ret.OutputTokens = response.Usage?.OutputTokens;
                ret.LeftOut = Cut(request, gateway.Subject.Capabilities.InputIncludesCached, response.Usage, window, sampling.MaxTokens);
                if (ret.LeftOut != null)
                {
                    ret.DurationMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    return ret;
                }
                ret.FinishReason = response.FinishReason;
                ret.Truncated = response.FinishReason == "length" || response.FinishReason == "max_tokens" || response.FinishReason == "MAX_TOKENS";
                ret.Empty = String.IsNullOrWhiteSpace(response.Content) && response.ToolCalls.Count < 1;
                ret.ToolCalls = benchmark.UsesTools ? response.ToolCalls : null;
                task.Score(item, response.Content, ret);
                if (!benchmark.Confidential) ret.Response = response.Content;
            }
            catch (SubjectException ex)
            {
                ret.Error = ex.Message;
            }
            ret.DurationMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            return ret;
        }

        // The estimate before the request can be too low, so the count of the endpoint decides once more. It is the window at most when a prompt was cut.
        private static string? Cut(SubjectRequest request, bool inputIncludesCached, TokenUsage? usage, ContextWindowFinding? window, int? maxTokens)
        {
            try
            {
                new PromptWatch(inputIncludesCached).Check(null, request.Messages, 0, usage);
            }
            catch (PromptCutException ex)
            {
                return ex.Message;
            }
            return window == null || usage == null ? null : WindowFit.Reason(PromptWatch.Reported(usage, inputIncludesCached), window, maxTokens);
        }

        // The window that decides which items fit, or null when the subject cannot tell.
        private static async Task<ContextWindowFinding?> WindowAsync(ISubject subject, CancellationToken token)
        {
            if (!(subject is IContextWindowSource source) || token.IsCancellationRequested) return null;
            try
            {
                return (await source.LoadContextWindowAsync(token).ConfigureAwait(false))?.Limit();
            }
            catch (Exception)
            {
                // Without a window every item is sent, and the count of the endpoint still shows most cut prompts.
                return null;
            }
        }

        private static async Task DescribeAsync(BenchmarkResult result, ISubject subject, CancellationToken token)
        {
            if (!(subject is IModelDescriber describer) || token.IsCancellationRequested) return;
            try
            {
                ModelDescription? told = await describer.DescribeModelAsync(token).ConfigureAwait(false);
                result.WeightsDigest = told?.WeightsDigest;
                result.Quantization = told?.Quantization;
                result.ContextTokens = told?.ContextTokens;
            }
            catch (OperationCanceledException)
            {
                // The replies are there. A description is only welcome.
            }
        }

        private static void Summarize(BenchmarkResult result, IBenchmarkTask task)
        {
            List<BenchmarkItemResult> answered = result.Items.Where(i => i.Error == null && i.LeftOut == null).ToList();
            result.Answered = answered.Count;
            result.Errors = result.Items.Count(i => i.Error != null);
            result.LeftOut = result.Items.Count(i => i.LeftOut != null);
            result.Truncated = answered.Count(i => i.Truncated);
            result.Empty = answered.Count(i => i.Empty);
            result.NotExtracted = answered.Count(i => i.Checks == null && i.Extracted == null);
            result.Complete = answered.Count + result.LeftOut == result.Planned;
            result.Metrics = task.Metrics(answered);
        }

        private static IBenchmarkTask TaskOf(BenchmarkDefinition benchmark)
        {
            switch (benchmark.Id)
            {
                case BenchmarkCatalog.IfEval: return new IfEvalTask();
                case BenchmarkCatalog.MmluPro: return new MmluProTask();
                case BenchmarkCatalog.Gsm8k: return new Gsm8kTask();
                case BenchmarkCatalog.Math: return new MathTask();
                case BenchmarkCatalog.Bbeh: return new BbehTask();
                case BenchmarkCatalog.Bfcl: return new BfclTask();
                case BenchmarkCatalog.GraphWalks: return new GraphWalksTask();
                case BenchmarkCatalog.Squad: return new SquadTask();
                case BenchmarkCatalog.CruxEval: return new CruxEvalTask();
                case BenchmarkCatalog.GpqaDiamond: return new GpqaTask();
                default: throw new WaffleConfigurationException("Unknown benchmark '" + benchmark.Id + "'. Benchmarks: " + String.Join(", ", BenchmarkCatalog.All().Select(b => b.Id)) + ".");
            }
        }

        private static async Task<List<BenchmarkItem>> LoadAsync(IBenchmarkTask task, BenchmarkDefinition benchmark, string? folder, string? supplied, int shots, List<BenchmarkFile> files, CancellationToken token)
        {
            bool own = benchmark.Files.Any(f => f.Url == null);
            if (own && String.IsNullOrWhiteSpace(supplied)) throw new WaffleConfigurationException(benchmark.Id + " needs a file from you: accept the terms at " + benchmark.Homepage + ", download " + benchmark.Files.First(f => f.Url == null).Name + " and name it.");
            if (!own && !String.IsNullOrWhiteSpace(supplied)) throw new WaffleConfigurationException(benchmark.Id + " uses its pinned files and takes no other.");
            if (!own && String.IsNullOrWhiteSpace(folder)) throw new WaffleConfigurationException("The folder with the files of " + benchmark.Id + " is required.");
            async Task<byte[]> ReadAsync(string name, CancellationToken t)
            {
                BenchmarkFile file = benchmark.Files.First(f => String.Equals(f.Name, name, StringComparison.Ordinal));
                if (file.Url != null)
                {
                    files.Add(file);
                    return await new BenchmarkStore(folder!).ReadAsync(benchmark, file, t).ConfigureAwait(false);
                }
                byte[] content = await File.ReadAllBytesAsync(supplied!, t).ConfigureAwait(false);
                files.Add(new BenchmarkFile { Name = file.Name, Revision = "supplied by the user", Sha256 = BenchmarkStore.Hash(content), Size = content.LongLength, License = file.License });
                return content;
            }

            try
            {
                List<BenchmarkItem> ret = await task.LoadAsync(ReadAsync, shots, token).ConfigureAwait(false);
                if (ret.Count < 1) throw new WaffleException("The data of " + benchmark.Id + " has no items.");
                if (ret.Select(i => i.Id).Distinct(StringComparer.Ordinal).Count() != ret.Count) throw new WaffleException("The data of " + benchmark.Id + " has an identifier twice.");
                return ret;
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is JsonException || ex is KeyNotFoundException || ex is InvalidOperationException || ex is IOException)
            {
                throw new WaffleException("The data of " + benchmark.Id + " cannot be read: " + ex.Message, ex);
            }
        }

        // What must be the same for replies to belong to one run.
        private static string Key(BenchmarkResult result)
        {
            BenchmarkSettings s = result.Settings;
            string settings = JsonSerializer.Serialize(new BenchmarkSettings { Sample = s.Sample, SampleSeed = s.SampleSeed, Shots = s.Shots, Sampling = s.Sampling }, BenchmarkJsonContext.Default.BenchmarkSettings);
            return BenchmarkStore.Hash(Encoding.UTF8.GetBytes(String.Join('\n', result.Files.Select(f => f.Sha256).Prepend(settings).Prepend(result.Model).Prepend(result.Benchmark))));
        }
    }
}
