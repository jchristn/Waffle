namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Console;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Performance;
    using Waffle.Subjects;
    using Waffle.Telemetry;

    /// <summary>
    /// waffle perf: measure latency, throughput, scaling and the context window of a model.
    /// </summary>
    public class PerfCommand : ICliCommand
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "perf"; }
        }

        /// <inheritdoc />
        public string Summary
        {
            get { return "Measure latency, throughput, scaling and context window, and suggest timeouts."; }
        }

        /// <inheritdoc />
        public string UsageLine
        {
            get { return "perf --model <name> [--probes <list>] [options]"; }
        }

        /// <inheritdoc />
        public int MaxPositionals
        {
            get { return 0; }
        }

        /// <inheritdoc />
        public List<OptionDefinition> Options()
        {
            return PerfOptions.All();
        }

        /// <inheritdoc />
        public async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments args, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(args);
            SubjectSpec spec = SubjectResolver.ResolveSpec(env, args);
            if (String.Equals(spec.Access, "harness", StringComparison.Ordinal))
                throw new CliUsageException("perf measures single requests, which a harness does not send. Use --access api or command.");
            // No tools are offered, so the subject does not need to support them.
            spec.EnableTools = false;
            PerformanceRequest request = new PerformanceRequest
            {
                Probes = PerfOptions.ToProbes(args),
                Settings = PerfOptions.ToSettings(args),
                Seed = args.GetInt("--seed"),
                Pricing = new PricingSettings { InputPerMillionTokens = args.GetDecimal("--price-input"), OutputPerMillionTokens = args.GetDecimal("--price-output") },
                RedactEndpoint = args.GetFlag("--redact-endpoint")
            };
            if (request.Settings.Limits?.MaxCostUsd != null && !args.Has("--price-input") && !args.Has("--price-output"))
                throw new CliUsageException("--max-cost-usd needs --price-input and/or --price-output.");
            string? trace = TraceFiles.FilePath(env, args);
            OutputTargets.Check(env, args, "--output", "--trace");
            string? profile = args.GetString("--run-profile");
            if (!String.IsNullOrEmpty(profile)) request.Profile = await RunProfileJson.ReadFileAsync(env.ResolvePath(profile), token).ConfigureAwait(false);

            SubjectBuildResult built = SubjectResolver.Build(env, spec);
            using (ISubject subject = built.Subject!)
            {
                foreach (string w in built.Warnings) await env.Stderr.WriteLineAsync("Warning: " + w).ConfigureAwait(false);
                request.Subject = subject;
                request.SecretValues = built.SecretValues;
                PerformanceEvaluator evaluator = new PerformanceEvaluator();
                if (args.GetFlag("--dry-run"))
                {
                    await env.Stdout.WriteAsync(PerformanceText.Plan(evaluator.Plan(request)).AsMemory(), token).ConfigureAwait(false);
                    return ExitCodes.Success;
                }
                JsonLinesTelemetrySink? sink = TraceFiles.Create(trace, false);
                if (sink != null)
                {
                    request.Telemetry = TraceFiles.Options(args);
                    request.TelemetrySink = sink;
                    request.Labels = TraceFiles.Labels();
                }
                PerformanceProgressPrinter? printer = args.GetFlag("--quiet") ? null : new PerformanceProgressPrinter(env.Stderr);
                PerformanceResult result = await evaluator.RunAsync(request, printer, token).ConfigureAwait(false);

                // A canceled measurement still writes what it has.
                string json = PerformanceJson.Serialize(result);
                string? output = args.GetString("--output");
                bool toStdout = output == "-";
                bool lost = false;
                if (!String.IsNullOrEmpty(output) && !toStdout)
                {
                    List<string> written = new List<string>();
                    lost = !await OutputFiles.TryWriteAsync(env, "--output", output, json + "\n", written).ConfigureAwait(false);
                    if (lost) await env.Stderr.WriteLineAsync("The JSON result goes to stdout instead.").ConfigureAwait(false);
                    else if (printer != null) await env.Stderr.WriteLineAsync("Wrote " + written[0]).ConfigureAwait(false);
                }
                await TraceFiles.AnnounceAsync(env, sink, printer == null).ConfigureAwait(false);
                bool asJson = toStdout || lost || args.GetString("--format") == "json";
                await OutputFiles.WriteAsync(env, null, asJson ? json : PerformanceText.Result(result), CancellationToken.None).ConfigureAwait(false);
                if (token.IsCancellationRequested) return ExitCodes.Canceled;
                if (lost) return ExitCodes.Failure;
                return result.Complete ? ExitCodes.Success : ExitCodes.Incomplete;
            }
        }
    }
}
