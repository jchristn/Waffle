namespace Waffle.Cli.Arguments
{
    using System;
    using System.Collections.Generic;
    using Waffle.Subjects.Api;
    using System.Globalization;
    using System.Linq;
    using Waffle.Catalog;
    using Waffle.Comparison;
    using Waffle.Telemetry;

    /// <summary>
    /// The option tables of every command. Each call returns new definitions. Thread safe (stateless).
    /// </summary>
    public static class OptionTables
    {
        /// <summary>
        /// Options that describe the subject (shared by run, check and profile save).
        /// </summary>
        /// <returns>Definitions.</returns>
        public static List<OptionDefinition> Subject()
        {
            return new List<OptionDefinition>
            {
                OptionDefinition.Str("--profile", "<name>", "Load a saved subject profile; options given here override it."),
                OptionDefinition.Str("--model", "<name>", "Model name sent to the provider or harness.", "required"),
                OptionDefinition.Str("--access", "<kind>", "How the model is reached.", "api", new List<string> { "api", "harness", "command" }),
                OptionDefinition.Str("--provider", "<name>", "API wire format.", "openai", ApiProviderNames.All.ToList()),
                OptionDefinition.Str("--endpoint", "<url>", "Base URL. Loopback defaults use 127.0.0.1. With ollama, a path other than /v1 means Ollama's own API below it.", "provider default"),
                OptionDefinition.Str("--api-key-env", "<NAME>", "Read the API key from environment variable NAME (preferred)."),
                new OptionDefinition { Name = "--api-key", Kind = OptionKindEnum.String, ValueName = "<value>", Help = "Literal API key. Accepted with a warning about shell history.", Secret = true },
                OptionDefinition.Str("--auth", "<mode>", "How the key is sent.", "provider default", new List<string> { "default", "bearer", "header", "query", "none" }),
                OptionDefinition.Str("--auth-header", "<name>", "Header name when --auth header."),
                new OptionDefinition { Name = "--header", Kind = OptionKindEnum.String, ValueName = "\"Name: value\"", Help = "Extra header, repeatable. The value is treated as a secret.", Repeatable = true, Secret = true },
                OptionDefinition.Str("--header-env", "\"Name=ENV_VAR\"", "Extra header whose value comes from the environment, repeatable.", "", null, true),
                OptionDefinition.Str("--tools", "<mode>", "Tool calling for agent dimensions.", "auto", new List<string> { "auto", "native", "off" }),
                OptionDefinition.Str("--harness", "<name>", "Harness adapter when --access harness."),
                OptionDefinition.Str("--harness-path", "<file>", "Harness executable.", "from PATH"),
                OptionDefinition.Str("--harness-arg", "<arg>", "Extra literal harness argument, repeatable.", "", null, true),
                OptionDefinition.Str("--harness-config-dir", "<dir>", "Harness config folder (account)."),
                OptionDefinition.Str("--harness-env", "NAME=ENV_VAR", "Environment for the harness, repeatable.", "", null, true),
                OptionDefinition.Flag("--harness-clean-env", "Give the harness a minimal environment plus --harness-env, so API keys and other variables in your shell do not reach it."),
                OptionDefinition.Str("--command", "<file>", "Executable for --access command."),
                OptionDefinition.Str("--command-arg", "<arg>", "Literal command argument, repeatable. {promptFile} and {prompt} are substituted.", "", null, true),
                OptionDefinition.Str("--command-input", "<mode>", "How the prompt reaches the command.", "stdin", new List<string> { "stdin", "file", "arg" }),
                OptionDefinition.Str("--command-output", "<mode>", "How the response is read.", "text", new List<string> { "text", "json" }),
                OptionDefinition.Str("--command-output-path", "<path>", "Dotted path into JSON output, for example choices.0.message.content."),
                OptionDefinition.Num("--timeout", OptionKindEnum.Int, "<seconds>", "Per request timeout.", 1, 3600, "300"),
                OptionDefinition.Num("--episode-timeout", OptionKindEnum.Int, "<seconds>", "Per harness episode timeout.", 10, 86400, "900")
            };
        }

        /// <summary>
        /// Judge options.
        /// </summary>
        /// <returns>Definitions.</returns>
        public static List<OptionDefinition> Judge()
        {
            return new List<OptionDefinition>
            {
                OptionDefinition.Str("--judge-model", "<name>", "Judge model. Without it, judged checks are not graded."),
                OptionDefinition.Str("--judge-provider", "<name>", "Judge API wire format.", "openai", ApiProviderNames.All.ToList()),
                OptionDefinition.Str("--judge-endpoint", "<url>", "Judge base URL.", "provider default"),
                OptionDefinition.Str("--judge-api-key-env", "<NAME>", "Environment variable holding the judge API key.", "WAFFLE_JUDGE_API_KEY"),
                OptionDefinition.Str("--judge-family", "<family>", "Override the judge's model family."),
                OptionDefinition.Str("--judge-calibration", "<file>", "Calibration result written by 'waffle judge calibrate --output'; its kappa is recorded.")
            };
        }

        /// <summary>
        /// Options of the run command.
        /// </summary>
        /// <returns>Definitions.</returns>
        public static List<OptionDefinition> Run()
        {
            List<OptionDefinition> list = Subject();
            list.AddRange(new List<OptionDefinition>
            {
                OptionDefinition.Flag("--keep-sandboxes", "Keep harness sandboxes for inspection."),
                OptionDefinition.Str("--dimensions", "<list>", "Comma-separated dimensions, sub-dimensions, presets; -name excludes.", DimensionCatalog.DefaultSelection, null, true),
                OptionDefinition.Str("--run-profile", "<file or name>", "Settings file, see 'waffle run-profile list'. Options given here replace its run and step values; its values for a dimension, sub-dimension or template still apply."),
                OptionDefinition.Str("--pack", "<pack or pack/task>", "Pack for the packs step of the run profile, repeatable.", "the packs that step has settings for", null, true),
                OptionDefinition.Flag("--allow-commands", "Let the packs run their commands on this computer. The commands and the content hash are printed first."),
                OptionDefinition.Str("--packs-dir", "<dir>", "Folder that holds packs.", "./packs, else the packs shipped with waffle"),
                OptionDefinition.Str("--workspace-dir", "<dir>", "Folder the workspaces of the packs are created in.", "temporary folder"),
                OptionDefinition.Flag("--keep-workspaces", "Leave the workspaces of the packs behind for inspection."),
                OptionDefinition.Str("--depth", "<depth>", "Cases per dimension and trials: quick 40 and 1 (a smoke test), standard 60 and 3, thorough 120 (30 per sub-dimension) and 5.", "standard", new List<string> { "quick", "standard", "thorough" }),
                OptionDefinition.Num("--cases", OptionKindEnum.Int, "<n>", "Minimum distinct applicable cases per dimension; overrides depth.", 1, 5000, "from depth"),
                OptionDefinition.Num("--sub-cases", OptionKindEnum.Int, "<n>", "Minimum distinct applicable cases per sub-dimension; overrides depth.", 0, 1000, "from depth"),
                OptionDefinition.Num("--variants", OptionKindEnum.Int, "<n>", "Fixed variants per template instead of case targets (repeats kept).", 1, 50, "case targets"),
                OptionDefinition.Num("--trials", OptionKindEnum.Int, "<n>", "Trials per case; overrides depth.", 1, 50, "from depth"),
                OptionDefinition.Num("--seed", OptionKindEnum.Int, "<n>", "Seed for every random choice.", Int32.MinValue, Int32.MaxValue, "random, recorded"),
                OptionDefinition.Num("--temperature", OptionKindEnum.Double, "<t>", "Sampling temperature.", 0, 2, "provider default"),
                OptionDefinition.Num("--top-p", OptionKindEnum.Double, "<p>", "Nucleus sampling.", 0, 1, "provider default"),
                OptionDefinition.Num("--max-tokens", OptionKindEnum.Int, "<n>", "Maximum output tokens per response.", 1, 10000000, "provider default"),
                OptionDefinition.Str("--reasoning-effort", "<level>", "Reasoning effort where the provider supports it.", "provider default", new List<string> { "none", "minimal", "low", "medium", "high", "xhigh", "max" }),
                OptionDefinition.Num("--max-context", OptionKindEnum.Int, "<tokens>", "Upper bound for long-context cases.", 1024, 2000000, "32768"),
                OptionDefinition.Num("--concurrency", OptionKindEnum.Int, "<n>", "Trials in flight.", 1, 64, "4"),
                OptionDefinition.Num("--rpm", OptionKindEnum.Int, "<n>", "Requests per minute cap.", 1, 1000000, "unlimited"),
                OptionDefinition.Num("--max-retries", OptionKindEnum.Int, "<n>", "Transient error retries.", 0, 20, "4"),
                OptionDefinition.Num("--max-tool-iterations", OptionKindEnum.Int, "<n>", "Tool loop limit per episode.", 1, 100, "12"),
                OptionDefinition.Num("--max-error-rate", OptionKindEnum.Double, "<0..1>", "Above this the run is incomplete (exit 3).", 0, 1, "0.05"),
                OptionDefinition.Num("--stop-after-errors", OptionKindEnum.Int, "<n>", "Stop early when the first n trials all fail with the same error; 0 never stops.", 0, 1000, "5"),
                OptionDefinition.Num("--max-tokens-total", OptionKindEnum.Long, "<n>", "Token budget; the run stops cleanly and is marked incomplete.", 1, Int64.MaxValue, "none"),
                OptionDefinition.Num("--max-requests", OptionKindEnum.Long, "<n>", "Request budget, retries included; the run stops cleanly and is marked incomplete.", 1, Int64.MaxValue, "none"),
                OptionDefinition.Str("--streaming", "<mode>", "Stream responses: off, on, or auto to stream where the provider supports it.", "off", new List<string> { "off", "on", "auto" }),
                OptionDefinition.Num("--attempt-timeout", OptionKindEnum.Int, "<seconds>", "Limit for one request, for the subject and the judge; replaces --timeout.", 1, 7200, "--timeout"),
                OptionDefinition.Num("--first-output-timeout", OptionKindEnum.Int, "<seconds>", "Limit until the first output of a streamed response.", 1, 7200, "none"),
                OptionDefinition.Num("--idle-timeout", OptionKindEnum.Int, "<seconds>", "Limit between two pieces of a streamed response.", 1, 7200, "none"),
                OptionDefinition.Num("--trial-timeout", OptionKindEnum.Int, "<seconds>", "Limit for one trial, without waiting for a place.", 1, 86400, "none"),
                OptionDefinition.Str("--on-trial-timeout", "<action>", "Count a trial that reaches its limit as an error, or as failed.", "error", new List<string> { "error", "fail" }),
                OptionDefinition.Num("--run-timeout", OptionKindEnum.Int, "<seconds>", "Limit for the whole run; it stops cleanly and is marked incomplete.", 1, 604800, "none"),
                OptionDefinition.Num("--pause", OptionKindEnum.Int, "<ms>", "Pause between trials, per place.", 0, 600000, "0"),
                OptionDefinition.Num("--max-cost-usd", OptionKindEnum.Decimal, "<x>", "Cost budget; needs prices.", 0, null, "none"),
                OptionDefinition.Flag("--limits-without-judge", "Let the token, request and cost budgets, and the limits of a run profile, count only the tested model and not the judge."),
                OptionDefinition.Num("--price-input", OptionKindEnum.Decimal, "<usd per MTok>", "Input price, enables cost estimates.", 0, null, "none"),
                OptionDefinition.Num("--price-output", OptionKindEnum.Decimal, "<usd per MTok>", "Output price, enables cost estimates.", 0, null, "none"),
                OptionDefinition.Str("--suite-dir", "<dir>", "Extra suites, repeatable (holdout cases).", "", null, true),
                OptionDefinition.Str("--output", "<file>", "JSON report path. - means stdout.", "stdout"),
                OptionDefinition.Str("--markdown", "<file>", "Markdown report path."),
                OptionDefinition.Str("--results-dir", "<dir>", "Write both reports with the standard names."),
                OptionDefinition.Str("--label", "<text>", "Added to file names and the report."),
                OptionDefinition.Str("--tag", "<name=value>", "A name and value kept in the report.", "", null, true),
                OptionDefinition.Str("--journal", "<file>", "Journal for 'waffle resume'. The file is kept after the run.", "a file in the configuration folder, deleted when the run is complete"),
                OptionDefinition.Flag("--no-journal", "Keep no journal; an interrupted run cannot be resumed."),
                OptionDefinition.Str("--transcripts", "<mode>", "Transcript retention.", "failed", new List<string> { "none", "failed", "all" }),
                OptionDefinition.Flag("--redact-endpoint", "Hide the subject and judge endpoint hosts in reports, including the recorded command line, and leave out the name of this computer."),
                OptionDefinition.Str("--fail-under", "<dim=score,...>", "Exit 1 when a listed dimension (or sub-dimension, or overall) scores below its threshold.", "", null, true),
                OptionDefinition.Flag("--dry-run", "Print the case count, request estimate and token estimate, then exit."),
                OptionDefinition.Flag("--yes", "Skip the confirmation of a harness, and of a command that works on task packs (required when not interactive)."),
                OptionDefinition.Flag("--quiet", "No progress or summary on stderr."),
                OptionDefinition.Flag("--no-color", "No ANSI colors."),
                OptionDefinition.Str("--log-file", "<file>", "Debug log through SyslogLogging (secrets redacted)."),
                OptionDefinition.Flag("--publish", "Publish the finished report to waffletest.com using --publish-api-key or WAFFLETEST_API_KEY."),
                OptionDefinition.Str("--publish-endpoint", "<url>", "Target WaffleTest SaaS base URL when --publish is set.", "https://waffletest.com"),
                new OptionDefinition { Name = "--publish-api-key", Kind = OptionKindEnum.String, ValueName = "<key>", Help = "Bearer API key for --publish (or set WAFFLETEST_API_KEY).", Secret = true },
                OptionDefinition.Str("--gpu", "<model>", "GPU model metadata attached when --publish is set."),
                OptionDefinition.Num("--vram-gb", OptionKindEnum.Double, "<gb>", "GPU VRAM in GB attached when --publish is set.", 0, 65536),
                OptionDefinition.Str("--hosting-type", "<kind>", "Hosting type attached when --publish is set.", "Unknown", new List<string> { "Unknown", "Local", "Cloud", "SelfHosted" })
            });
            list.AddRange(Judge());
            list.Add(OptionDefinition.Num("--judge-price-input", OptionKindEnum.Decimal, "<usd per MTok>", "Input price of the judge, for its part of the cost and of --max-cost-usd.", 0, null, "none"));
            list.Add(OptionDefinition.Num("--judge-price-output", OptionKindEnum.Decimal, "<usd per MTok>", "Output price of the judge.", 0, null, "none"));
            list.Add(OptionDefinition.Num("--judge-votes", OptionKindEnum.Int, "<n>", "Votes per judged check, an odd number.", 1, 15, "1"));
            list.Add(OptionDefinition.Str("--judge-vote-policy", "<policy>", "How the votes decide.", "majority", new List<string> { "majority", "unanimous" }));
            list.AddRange(Tracing(""));
            return list;
        }

        /// <summary>
        /// Options for the trace file of a command that sends requests.
        /// </summary>
        /// <param name="prefix">Start of each help text, such as "run: " where only one action writes a trace. Not null.</param>
        /// <returns>Definitions.</returns>
        public static List<OptionDefinition> Tracing(string prefix)
        {
            ArgumentNullException.ThrowIfNull(prefix);
            return new List<OptionDefinition>
            {
                OptionDefinition.Str("--trace", "<file>", prefix + "Write a trace for 'waffle trace', compressed with gzip. Usual name: <name>.trace.jsonl.gz."),
                OptionDefinition.Str("--telemetry-level", "<level>", prefix + "How much the trace holds.", "standard, or the run profile", new List<string> { "summary", "standard", "full" }),
                OptionDefinition.Str("--capture-content", "<mode>", prefix + "Keep prompts, responses and other content in the trace.", "failed trials at standard, all at full", new List<string> { "on", "off" })
            };
        }

        /// <summary>
        /// Options of the resume command: those of run, without the ones that make no sense for a run that has started.
        /// </summary>
        /// <returns>Definitions.</returns>
        public static List<OptionDefinition> Resume()
        {
            List<OptionDefinition> list = Run();
            list.RemoveAll(o => o.Name == "--journal" || o.Name == "--no-journal" || o.Name == "--dry-run");
            list.Add(RetryErrors());
            return list;
        }

        /// <summary>
        /// The option of resume that run does not have.
        /// </summary>
        /// <returns>Definition.</returns>
        public static OptionDefinition RetryErrors()
        {
            return OptionDefinition.Flag("--retry-errors", "Run trials again that ended with an error, for example because the endpoint was away. The extra attempts can raise the scores.");
        }

        /// <summary>
        /// Options of 'waffle journal'.
        /// </summary>
        /// <returns>New list.</returns>
        public static List<OptionDefinition> Journal()
        {
            return new List<OptionDefinition>
            {
                OptionDefinition.Str("--older-than", "<age>", "Only journals last written longer ago than this, such as 30d or 12h (1h to 3650d). delete needs it."),
                OptionDefinition.Flag("--dry-run", "With delete: show what would be deleted, and delete nothing."),
                OptionDefinition.Flag("--yes", "With delete: do not ask before deleting.")
            };
        }

        /// <summary>
        /// Options of the run-profile command: the settings of run that a profile can also hold, and the output.
        /// </summary>
        /// <returns>Definitions.</returns>
        public static List<OptionDefinition> RunProfile()
        {
            string[] settings =
            {
                "--dimensions", "--depth", "--cases", "--sub-cases", "--variants", "--trials", "--seed", "--temperature", "--top-p", "--max-tokens", "--reasoning-effort", "--max-context", "--concurrency", "--rpm",
                "--max-retries", "--max-tool-iterations", "--max-error-rate", "--stop-after-errors", "--max-tokens-total", "--max-requests", "--limits-without-judge", "--streaming", "--attempt-timeout", "--first-output-timeout", "--idle-timeout",
                "--trial-timeout", "--on-trial-timeout", "--run-timeout", "--pause", "--tools", "--suite-dir", "--judge-votes", "--judge-vote-policy"
            };
            List<OptionDefinition> list = Run().Where(o => settings.Contains(o.Name, StringComparer.Ordinal)).ToList();
            list.Add(OptionDefinition.Flag("--all", "With resolve: also list the settings that have their default value."));
            list.Add(OptionDefinition.Str("--format", "<fmt>", "With resolve: output format.", "table", new List<string> { "table", "json" }));
            return list;
        }

        /// <summary>
        /// Options of the check command.
        /// </summary>
        /// <returns>Definitions.</returns>
        public static List<OptionDefinition> Check()
        {
            List<OptionDefinition> list = Subject();
            list.AddRange(Judge());
            list.Add(OptionDefinition.Flag("--yes", "Skip the harness confirmation prompt (required when not interactive)."));
            list.Add(OptionDefinition.Flag("--no-color", "No ANSI colors."));
            return list;
        }

        /// <summary>
        /// Options of the list command.
        /// </summary>
        /// <returns>Definitions.</returns>
        public static List<OptionDefinition> List()
        {
            return new List<OptionDefinition>
            {
                OptionDefinition.Str("--dimensions", "<list>", "Limit 'list cases' to a selection.", "full", null, true),
                OptionDefinition.Str("--suite-dir", "<dir>", "Extra suites, repeatable.", "", null, true)
            };
        }

        /// <summary>
        /// Options of the validate command.
        /// </summary>
        /// <returns>Definitions.</returns>
        public static List<OptionDefinition> Validate()
        {
            return new List<OptionDefinition>
            {
                OptionDefinition.Str("--suite-dir", "<dir>", "Suite folder to validate, repeatable. Without it the built-in suites are validated.", "", null, true)
            };
        }

        /// <summary>
        /// Options of the trace command.
        /// </summary>
        /// <returns>Definitions.</returns>
        public static List<OptionDefinition> Trace()
        {
            return new List<OptionDefinition>
            {
                OptionDefinition.Str("--kind", "<kind>", "Records of this kind, repeatable: Attempt, Check, Trial and so on.", "", new List<string>(Enum.GetNames<TelemetryRecordKindEnum>()), true),
                OptionDefinition.Str("--status", "<status>", "Records with this status, repeatable.", "", new List<string>(Enum.GetNames<TelemetryStatusEnum>()), true),
                OptionDefinition.Flag("--failed", "Only work that failed, had an error, timed out, was canceled or was interrupted."),
                OptionDefinition.Str("--dimension", "<id>", "Records of cases of this dimension, repeatable.", "", null, true),
                OptionDefinition.Str("--case", "<text>", "Records of cases whose id contains this text."),
                OptionDefinition.Num("--trial", OptionKindEnum.Int, "<n>", "Records of this trial.", 1, Int32.MaxValue),
                OptionDefinition.Str("--below", "<id>", "The record with this id and everything below it."),
                OptionDefinition.Num("--slowest", OptionKindEnum.Int, "<n>", "list: the records that took longest, slowest first.", 1, 1000000),
                OptionDefinition.Num("--limit", OptionKindEnum.Int, "<n>", "list: most records to print.", 1, 1000000, "50"),
                OptionDefinition.Str("--fields", "<a,b>", "list and csv: fields to show, as in docs/TELEMETRY.md.", "depends on the kind"),
                OptionDefinition.Str("--format", "<fmt>", "summary: table or json. list: table, jsonl or csv. export: jsonl or csv.", "table; export: jsonl", new List<string> { "table", "json", "jsonl", "csv" }),
                OptionDefinition.Str("--output", "<file>", "Write to a file. A name that ends in .gz is compressed."),
                OptionDefinition.Flag("--no-color", "No ANSI colors.")
            };
        }

        /// <summary>
        /// Options of the compare command.
        /// </summary>
        /// <returns>Definitions.</returns>
        public static List<OptionDefinition> Compare()
        {
            return new List<OptionDefinition>
            {
                OptionDefinition.Str("--baseline", "<a.json>", "Baseline report.", "required"),
                OptionDefinition.Str("--candidate", "<b.json>", "Candidate report.", "required"),
                OptionDefinition.Num("--tolerance", OptionKindEnum.Double, "<0..1>", "Drops smaller than this are never a regression.", 0, 1, ComparisonOptions.DefaultTolerance.ToString(CultureInfo.InvariantCulture)),
                OptionDefinition.Num("--resamples", OptionKindEnum.Int, "<n>", "Paired bootstrap resamples.", 100, 1000000, "2000"),
                OptionDefinition.Num("--seed", OptionKindEnum.Int, "<n>", "Bootstrap seed.", Int32.MinValue, Int32.MaxValue, "1234"),
                OptionDefinition.Flag("--allow-partial", "Compare matched cases when the case sets differ."),
                OptionDefinition.Str("--output", "<base>", "Write <base>.md and <base>.json."),
                OptionDefinition.Str("--format", "<fmt>", "Format printed to stdout.", "table on a terminal, else md", new List<string> { "table", "md", "json" }),
                OptionDefinition.Flag("--no-color", "No ANSI colors.")
            };
        }

        /// <summary>
        /// Options of the rank command.
        /// </summary>
        /// <returns>Definitions.</returns>
        public static List<OptionDefinition> Rank()
        {
            return new List<OptionDefinition>
            {
                OptionDefinition.Str("--dimension", "<id>", "Rank by this dimension alone.", "those of the selection ranking"),
                OptionDefinition.Flag("--tests", "Check the tests instead of the models: how many solve each, and whether it tells good models from weak ones. Needs five models."),
                OptionDefinition.Str("--format", "<fmt>", "Output format.", "md", new List<string> { "md", "json" }),
                OptionDefinition.Str("--output", "<file>", "Write to a file.", "stdout")
            };
        }

        /// <summary>
        /// Options of the report command.
        /// </summary>
        /// <returns>Definitions.</returns>
        public static List<OptionDefinition> Report()
        {
            return new List<OptionDefinition>
            {
                OptionDefinition.Str("--format", "<fmt>", "Output format.", "table on a terminal, else md", new List<string> { "table", "md", "json" }),
                OptionDefinition.Str("--output", "<file>", "Output file.", "stdout"),
                OptionDefinition.Flag("--no-color", "No ANSI colors.")
            };
        }

        /// <summary>
        /// Options of the replay command.
        /// </summary>
        /// <returns>Definitions.</returns>
        public static List<OptionDefinition> Replay()
        {
            List<OptionDefinition> list = new List<OptionDefinition>
            {
                OptionDefinition.Str("--output", "<file>", "JSON report path. - means stdout.", "stdout"),
                OptionDefinition.Str("--markdown", "<file>", "Markdown report path.")
            };
            list.AddRange(Judge());
            return list;
        }

        /// <summary>
        /// Options of the judge calibrate command.
        /// </summary>
        /// <returns>Definitions.</returns>
        public static List<OptionDefinition> JudgeCalibrate()
        {
            List<OptionDefinition> list = new List<OptionDefinition>
            {
                OptionDefinition.Str("--labels", "<file>", "Human-labeled verdicts.", "required"),
                OptionDefinition.Str("--output", "<file>", "Write the calibration result as JSON (usable with --judge-calibration)."),
                OptionDefinition.Num("--timeout", OptionKindEnum.Int, "<seconds>", "Per request timeout.", 1, 3600, "300")
            };
            list.AddRange(Judge().Where(o => o.Name != "--judge-calibration"));
            return list;
        }

        /// <summary>
        /// Options of the view and tui commands.
        /// </summary>
        /// <returns>Definitions.</returns>
        public static List<OptionDefinition> Tui()
        {
            return new List<OptionDefinition>
            {
                OptionDefinition.Str("--results-dir", "<dir>", "Results folder shown on the home screen.", "from settings")
            };
        }

        /// <summary>
        /// Options of the profile command.
        /// </summary>
        /// <returns>Definitions.</returns>
        public static List<OptionDefinition> Profile()
        {
            List<OptionDefinition> list = Subject();
            list.RemoveAll(o => o.Name == "--profile");
            return list;
        }

        /// <summary>
        /// Options of the pack command.
        /// </summary>
        /// <returns>Definitions.</returns>
        public static List<OptionDefinition> Pack()
        {
            List<OptionDefinition> list = new List<OptionDefinition>
            {
                OptionDefinition.Flag("--allow-commands", "Let the packs run their commands on this computer. The commands and the content hash are printed first."),
                OptionDefinition.Str("--packs-dir", "<dir>", "Folder that holds packs.", "./packs, else the packs shipped with waffle"),
                OptionDefinition.Flag("--require-complete", "validate: fail when a task could not run or was skipped."),
                OptionDefinition.Str("--verdicts", "<list>", "convert: every verdict the original tool knows, comma separated."),
                OptionDefinition.Num("--trials", OptionKindEnum.Int, "<n>", "run: trials per task.", 1, 50, "3, or the run profile"),
                OptionDefinition.Num("--trial-timeout", OptionKindEnum.Int, "<seconds>", "run: longest the agent may work on one trial.", 1, 86400, "the pack, else 3600"),
                OptionDefinition.Num("--concurrency", OptionKindEnum.Int, "<n>", "Trials, or tasks per validated pack, at the same time.", 1, 64, "4"),
                OptionDefinition.Str("--run-profile", "<file>", "run: run profile with settings for the packs step."),
                OptionDefinition.Str("--output", "<file>", "run: write the results as JSON. - means stdout."),
                OptionDefinition.Str("--workspace-dir", "<dir>", "Folder the workspaces are created in.", "temporary folder"),
                OptionDefinition.Flag("--keep-workspaces", "Leave the workspaces behind for inspection."),
                OptionDefinition.Flag("--yes", "Skip the confirmation of a harness, and of a command that works on task packs (required when not interactive).")
            };
            list.AddRange(Tracing("run: "));
            list.AddRange(Subject());
            list.AddRange(Judge());
            return list;
        }

        /// <summary>
        /// Options of 'waffle runner'. The command itself checks which apply to which action.
        /// </summary>
        /// <returns>Options.</returns>
        public static List<OptionDefinition> Runner()
        {
            List<OptionDefinition> list = new List<OptionDefinition>
            {
                OptionDefinition.Str("--server", "<url>", "enroll: address of the Waffle server."),
                new OptionDefinition { Name = "--token", Kind = OptionKindEnum.String, ValueName = "<token>", Help = "enroll: one-time token from the server.", DefaultText = "WAFFLE_RUNNER_TOKEN", Secret = true },
                OptionDefinition.Str("--name", "<name>", "enroll: name of this runner, when it was given none on the server.", "computer name"),
                OptionDefinition.Flag("--allow-insecure", "enroll: allow http to another computer. The credential and results then travel unprotected."),
                OptionDefinition.Flag("--replace", "enroll: replace an earlier enrollment."),
                OptionDefinition.Str("--labels", "<list>", "enroll, run: comma-separated labels, for example gpu,office."),
                OptionDefinition.Num("--max-runs", OptionKindEnum.Int, "<n>", "run: runs at a time.", 1, 64, "from runner.json"),
                OptionDefinition.Str("--log-file", "<file>", "run: write the log to this file.", "stderr"),
                OptionDefinition.Flag("--json", "status: print JSON."),
                OptionDefinition.Str("--host", "<host>", "allow key: host that may receive the key, repeatable. host, host:port or *.example.com.", "", null, true),
                OptionDefinition.Flag("--dry-run", "install-service, uninstall-service: show what would be done."),
                OptionDefinition.Str("--runner-dir", "<dir>", "Folder with the credential, policy and unsent results.", "runner in the config folder")
            };
            list.AddRange(Subject().Where(o => o.Name.StartsWith("--harness-", StringComparison.Ordinal) || o.Name.StartsWith("--command", StringComparison.Ordinal)));
            foreach (OptionDefinition o in list.Where(o => o.Name.StartsWith("--harness-", StringComparison.Ordinal))) o.Help = "allow harness: " + o.Help;
            foreach (OptionDefinition o in list.Where(o => o.Name.StartsWith("--command", StringComparison.Ordinal))) o.Help = "allow command: " + o.Help;
            return list;
        }
    }
}
