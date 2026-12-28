namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Benchmarks;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Console;
    using Waffle.Cli.Profiles;
    using Waffle.Exceptions;
    using Waffle.Ranking;
    using Waffle.Subjects;

    /// <summary>
    /// waffle benchmark: run public benchmarks and compare the results with published scores.
    /// </summary>
    public class BenchmarkCommand : ICliCommand
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "benchmark"; }
        }

        /// <inheritdoc />
        public string Summary
        {
            get { return "Run public benchmarks, such as IFEval and GSM8K, and compare with published scores."; }
        }

        /// <inheritdoc />
        public string UsageLine
        {
            get { return "benchmark list | download <benchmark>... | run <benchmark> [subject options] | score <result.json> | compare <result.json>... | correlate <report.json|result.json>..."; }
        }

        /// <inheritdoc />
        public int MaxPositionals
        {
            get { return Int32.MaxValue; }
        }

        /// <inheritdoc />
        public List<OptionDefinition> Options()
        {
            return BenchmarkOptions.All();
        }

        /// <inheritdoc />
        public async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments args, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(args);
            string action = args.Positionals.Count > 0 ? args.Positionals[0] : throw new CliUsageException("benchmark needs one of: list, download, run, score, compare, correlate.");
            List<string> names = args.Positionals.Skip(1).ToList();
            string folder = args.Has("--data-dir") ? env.ResolvePath(args.GetString("--data-dir")) : ConfigPaths.DefaultCacheDirectory(env.GetEnvironmentVariable, "benchmarks");
            switch (action)
            {
                case "list":
                    if (names.Count > 0) throw new CliUsageException("benchmark list takes no names.");
                    await OutputFiles.WriteAsync(env, null, BenchmarkText.List(BenchmarkCatalog.All()), token).ConfigureAwait(false);
                    return ExitCodes.Success;
                case "download":
                    return await DownloadAsync(env, args, names, folder, token).ConfigureAwait(false);
                case "run":
                    return await RunAsync(env, args, Find(One(names, "run", "benchmark")), folder, token).ConfigureAwait(false);
                case "score":
                    return await ScoreAsync(env, args, One(names, "score", "result file"), folder, token).ConfigureAwait(false);
                case "correlate":
                    return await CorrelateAsync(env, args, names, token).ConfigureAwait(false);
                case "compare":
                    return await CompareAsync(env, args, names, token).ConfigureAwait(false);
                default:
                    throw new CliUsageException("Unknown action '" + action + "'. benchmark needs one of: list, download, run, score, compare, correlate.");
            }
        }

        private static string One(List<string> names, string action, string what)
        {
            return names.Count == 1 ? names[0] : throw new CliUsageException("benchmark " + action + " needs one " + what + ".");
        }

        private static BenchmarkDefinition Find(string name)
        {
            return BenchmarkCatalog.Find(name) ?? throw new CliUsageException("Unknown benchmark '" + name + "'. Benchmarks: " + String.Join(", ", BenchmarkCatalog.All().Select(b => b.Id)) + ".");
        }

        private static async Task<int> DownloadAsync(CliEnvironment env, ParsedArguments args, List<string> names, string folder, CancellationToken token)
        {
            if (names.Count < 1) throw new CliUsageException("benchmark download needs the name of a benchmark. 'waffle benchmark list' shows them.");
            BenchmarkStore store = new BenchmarkStore(folder);
            foreach (BenchmarkDefinition b in names.Select(Find).ToList())
            {
                if (!args.GetFlag("--quiet")) await env.Stderr.WriteLineAsync(b.Id + ": license " + b.License + ", see " + b.LicenseUrl).ConfigureAwait(false);
                List<BenchmarkFile> loaded = await store.DownloadAsync(b, token).ConfigureAwait(false);
                await env.Stdout.WriteLineAsync(b.Id + ": " + (loaded.Count < 1 ? "already in " : "downloaded " + String.Join(", ", loaded.Select(f => f.Name)) + " to ") + folder).ConfigureAwait(false);
            }
            return ExitCodes.Success;
        }

        private static async Task<int> RunAsync(CliEnvironment env, ParsedArguments args, BenchmarkDefinition benchmark, string folder, CancellationToken token)
        {
            SubjectSpec spec = SubjectResolver.ResolveSpec(env, args);
            if (String.Equals(spec.Access, "harness", StringComparison.Ordinal)) throw new CliUsageException("A harness adds its own prompt and tools, so benchmark cannot use it. Use --access api or command.");
            spec.EnableTools = benchmark.UsesTools;
            BenchmarkRequest request = BenchmarkOptions.ToRequest(args, benchmark);
            OutputTargets.Check(env, args, "--output", "--journal");
            string? output = args.GetString("--output");
            bool toFile = !String.IsNullOrEmpty(output) && output != "-";
            bool ownJournal = args.Has("--journal");
            request.DataDirectory = folder;
            if (args.Has("--dataset-file")) request.DatasetFile = env.ResolvePath(args.GetString("--dataset-file"));
            if (ownJournal) request.JournalPath = env.ResolvePath(args.GetString("--journal"));
            else if (toFile) request.JournalPath = env.ResolvePath(output) + ".journal";

            SubjectBuildResult built = SubjectResolver.Build(env, spec);
            using (ISubject subject = built.Subject!)
            {
                foreach (string w in built.Warnings) await env.Stderr.WriteLineAsync("Warning: " + w).ConfigureAwait(false);
                request.Subject = subject;
                BenchmarkResult result;
                try
                {
                    result = await new BenchmarkRunner().RunAsync(request, args.GetFlag("--quiet") ? null : new BenchmarkProgressPrinter(env.Stderr), token).ConfigureAwait(false);
                }
                catch (WaffleConfigurationException e)
                {
                    throw new CliUsageException(e.Message);
                }
                int written = await WriteAsync(env, args, result).ConfigureAwait(false);
                // The result holds everything the journal does.
                if (written == ExitCodes.Success && toFile && result.Complete && !ownJournal) File.Delete(request.JournalPath!);
                if (token.IsCancellationRequested) return ExitCodes.Canceled;
                return written != ExitCodes.Success ? written : result.Complete ? ExitCodes.Success : ExitCodes.Incomplete;
            }
        }

        private static async Task<int> ScoreAsync(CliEnvironment env, ParsedArguments args, string file, string folder, CancellationToken token)
        {
            BenchmarkResult result = await LoadAsync(env, file, token).ConfigureAwait(false);
            await new BenchmarkRunner().RescoreAsync(result, Find(result.Benchmark), folder, token).ConfigureAwait(false);
            return await WriteAsync(env, args, result).ConfigureAwait(false);
        }

        private static async Task<int> CompareAsync(CliEnvironment env, ParsedArguments args, List<string> files, CancellationToken token)
        {
            if (files.Count < 1) throw new CliUsageException("benchmark compare needs at least one result file.");
            List<BenchmarkComparison> all = new List<BenchmarkComparison>();
            StringBuilder sb = new StringBuilder();
            foreach (string file in files)
            {
                BenchmarkResult result = await LoadAsync(env, file, token).ConfigureAwait(false);
                List<BenchmarkComparison> found = BenchmarkComparer.Compare(result, args.GetString("--published-as"));
                all.AddRange(found);
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(BenchmarkText.Comparison(result, found));
            }
            await OutputFiles.WriteAsync(env, null, args.GetString("--format") == "json" ? BenchmarkJson.Serialize(all) : sb.ToString(), token).ConfigureAwait(false);
            return ExitCodes.Success;
        }

        // Reports of Waffle and results of benchmarks are told apart by their content.
        private static async Task<int> CorrelateAsync(CliEnvironment env, ParsedArguments args, List<string> files, CancellationToken token)
        {
            List<RankingRun> runs = new List<RankingRun>();
            List<BenchmarkResult> results = new List<BenchmarkResult>();
            foreach (string file in files)
            {
                string path = env.ResolvePath(file);
                if (!File.Exists(path)) throw new CliUsageException("There is no file " + path + ".");
                string text = await File.ReadAllTextAsync(path, token).ConfigureAwait(false);
                if (BenchmarkJson.IsResult(text)) results.Add(BenchmarkJson.Deserialize(text));
                else runs.Add(RankingRun.From(await ReportLoader.ReadAsync(env, file, token).ConfigureAwait(false)));
            }
            if (runs.Count < 2 || results.Count < 2) throw new CliUsageException("benchmark correlate needs the reports of at least two models and their benchmark results.");
            AgreementOptions options = new AgreementOptions { Development = args.GetStrings("--development") };
            AgreementResult result = BenchmarkAgreement.Compare(runs, results, options);
            string shown = args.GetString("--format") == "json" ? AgreementWriter.ToJson(result) : AgreementWriter.ToMarkdown(result);
            string written = await OutputFiles.WriteAsync(env, args.GetString("--output"), shown, token).ConfigureAwait(false);
            if (written != "stdout") await env.Stderr.WriteLineAsync("Wrote " + written).ConfigureAwait(false);
            return ExitCodes.Success;
        }

        private static async Task<BenchmarkResult> LoadAsync(CliEnvironment env, string file, CancellationToken token)
        {
            string path = env.ResolvePath(file);
            if (!File.Exists(path)) throw new CliUsageException("There is no file " + path + ".");
            return BenchmarkJson.Deserialize(await File.ReadAllTextAsync(path, token).ConfigureAwait(false));
        }

        // A canceled run still writes what it has.
        private static async Task<int> WriteAsync(CliEnvironment env, ParsedArguments args, BenchmarkResult result)
        {
            string json = BenchmarkJson.Serialize(result);
            string? output = args.GetString("--output");
            bool toStdout = output == "-" || args.GetString("--format") == "json";
            bool lost = false;
            if (!String.IsNullOrEmpty(output) && output != "-")
            {
                List<string> written = new List<string>();
                lost = !await OutputFiles.TryWriteAsync(env, "--output", output, json + "\n", written).ConfigureAwait(false);
                if (!lost && !args.GetFlag("--quiet")) await env.Stderr.WriteLineAsync("Wrote " + written[0]).ConfigureAwait(false);
            }
            await OutputFiles.WriteAsync(env, null, toStdout || lost ? json : BenchmarkText.Result(result), CancellationToken.None).ConfigureAwait(false);
            return lost ? ExitCodes.Failure : ExitCodes.Success;
        }
    }
}
