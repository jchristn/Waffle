namespace Waffle.Cli.Arguments
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Benchmarks;
    using Waffle.Cli.Commands;
    using Waffle.Exceptions;
    using Waffle.Subjects;

    /// <summary>
    /// Options of the benchmark command and their mapping to a request. Thread safe (stateless).
    /// </summary>
    public static class BenchmarkOptions
    {
        private static readonly string[] _SubjectOptions = new string[]
        {
            "--profile", "--model", "--access", "--provider", "--endpoint", "--api-key-env", "--api-key", "--auth", "--auth-header", "--header", "--header-env",
            "--command", "--command-arg", "--command-input", "--command-output", "--command-output-path", "--timeout"
        };

        /// <summary>
        /// The option table.
        /// </summary>
        /// <returns>New definitions.</returns>
        public static List<OptionDefinition> All()
        {
            List<OptionDefinition> list = OptionTables.Subject().Where(o => _SubjectOptions.Contains(o.Name, StringComparer.Ordinal)).ToList();
            // A harness adds its own prompt and tools, so its scores could not be compared with published ones.
            OptionDefinition access = list.First(o => o.Name == "--access");
            access.Allowed = new List<string> { "api", "command" };
            list.Add(OptionDefinition.Str("--data-dir", "<dir>", "Folder with the downloaded files.", "waffle/benchmarks in the user's cache folder"));
            list.Add(OptionDefinition.Str("--dataset-file", "<file>", "run: file of a benchmark that Waffle may not download, such as gpqa_diamond.csv."));
            list.Add(OptionDefinition.Num("--sample", OptionKindEnum.Int, "<n>", "run: draw this many items, with a fixed share for each category.", 1, 1000000, "all items; 700 of mmlu-pro"));
            list.Add(OptionDefinition.Flag("--all-items", "run: take every item of the benchmark."));
            list.Add(OptionDefinition.Num("--sample-seed", OptionKindEnum.Int, "<n>", "run: seed of the draw. Any other value gives another sample.", Int32.MinValue, Int32.MaxValue, "20260601"));
            list.Add(OptionDefinition.Num("--shots", OptionKindEnum.Int, "<n>", "run: worked examples before each question of mmlu-pro.", 0, 5, "5"));
            list.Add(OptionDefinition.Num("--temperature", OptionKindEnum.Double, "<t>", "run: sampling temperature.", 0, 2, "0"));
            list.Add(OptionDefinition.Flag("--provider-sampling", "run: send no temperature, so that the provider's default applies."));
            list.Add(OptionDefinition.Num("--top-p", OptionKindEnum.Double, "<p>", "run: nucleus sampling.", 0, 1, "provider default"));
            list.Add(OptionDefinition.Num("--max-tokens", OptionKindEnum.Int, "<n>", "run: maximum output tokens per reply, reasoning included.", 1, 10000000, "4096"));
            list.Add(OptionDefinition.Str("--reasoning-effort", "<level>", "run: reasoning effort where the provider supports it.", "provider default", new List<string> { "none", "minimal", "low", "medium", "high", "xhigh", "max" }));
            list.Add(OptionDefinition.Num("--concurrency", OptionKindEnum.Int, "<n>", "run: requests at the same time.", 1, 64, "4"));
            list.Add(OptionDefinition.Num("--max-retries", OptionKindEnum.Int, "<n>", "run: transient error retries.", 0, 20, "4"));
            list.Add(OptionDefinition.Num("--rpm", OptionKindEnum.Int, "<n>", "run: requests per minute cap.", 1, 1000000, "unlimited"));
            list.Add(OptionDefinition.Num("--max-tokens-total", OptionKindEnum.Long, "<n>", "run: token budget; the run stops cleanly and is marked incomplete.", 1, Int64.MaxValue, "none"));
            list.Add(OptionDefinition.Str("--journal", "<file>", "run: file that keeps each reply. The same command continues an interrupted run from it.", "the output file with .journal"));
            list.Add(OptionDefinition.Str("--output", "<file>", "run, score, correlate: write the result to a file."));
            list.Add(OptionDefinition.Str("--format", "<fmt>", "Format printed to stdout.", "text", new List<string> { "text", "json" }));
            list.Add(OptionDefinition.Str("--published-as", "<model>", "compare: name of the model whose published scores are used.", "the model of the result"));
            list.Add(OptionDefinition.Str("--development", "<model>", "correlate: model whose replies were used to improve tests, or <model>=<dimension>. Repeatable.", repeatable: true));
            list.Add(OptionDefinition.Flag("--redact-endpoint", "run: leave the address of the provider out of the result."));
            list.Add(OptionDefinition.Flag("--quiet", "run, download: no progress on stderr."));
            return list;
        }

        /// <summary>
        /// The request for a run, without its subject.
        /// </summary>
        /// <param name="a">Parsed arguments. Not null.</param>
        /// <param name="benchmark">Benchmark. Not null.</param>
        /// <returns>Request.</returns>
        /// <exception cref="CliUsageException">Options contradict each other.</exception>
        public static BenchmarkRequest ToRequest(ParsedArguments a, BenchmarkDefinition benchmark)
        {
            ArgumentNullException.ThrowIfNull(a);
            ArgumentNullException.ThrowIfNull(benchmark);
            if (a.GetFlag("--all-items") && a.Has("--sample")) throw new CliUsageException("Give --sample or --all-items, not both.");
            if (a.GetFlag("--provider-sampling") && a.Has("--temperature")) throw new CliUsageException("Give --temperature or --provider-sampling, not both.");
            try
            {
                BenchmarkRequest ret = new BenchmarkRequest
                {
                    Benchmark = benchmark,
                    Sample = a.GetInt("--sample"),
                    All = a.GetFlag("--all-items"),
                    Shots = a.GetInt("--shots"),
                    Sampling = new SamplingSettings
                    {
                        Temperature = a.GetFlag("--provider-sampling") ? null : a.GetDouble("--temperature") ?? 0,
                        TopP = a.GetDouble("--top-p"),
                        MaxTokens = a.GetInt("--max-tokens") ?? 4096,
                        ReasoningEffort = a.GetString("--reasoning-effort")
                    },
                    Concurrency = a.GetInt("--concurrency") ?? 4,
                    MaxRetries = a.GetInt("--max-retries") ?? 4,
                    RequestsPerMinute = a.GetInt("--rpm"),
                    MaxTotalTokens = a.GetLong("--max-tokens-total"),
                    RedactEndpoint = a.GetFlag("--redact-endpoint")
                };
                ret.SampleSeed = a.GetInt("--sample-seed") ?? ret.SampleSeed;
                return ret;
            }
            catch (WaffleConfigurationException e)
            {
                throw new CliUsageException(CliText.Sentence(e.Message));
            }
        }
    }
}
