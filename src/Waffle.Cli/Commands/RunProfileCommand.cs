namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Profiles;
    using Waffle.Configuration;
    using Waffle.Exceptions;

    /// <summary>
    /// waffle run-profile list|show|validate|resolve: the settings files that 'waffle run --run-profile' uses.
    /// </summary>
    public class RunProfileCommand : ICliCommand
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "run-profile"; }
        }

        /// <inheritdoc />
        public string Summary
        {
            get { return "List, show, check or resolve run profiles: settings files for 'waffle run --run-profile'."; }
        }

        /// <inheritdoc />
        public string UsageLine
        {
            get { return "run-profile list | show <file or name> | validate <file or name> | resolve <file or name> [run options]"; }
        }

        /// <inheritdoc />
        public int MaxPositionals
        {
            get { return 2; }
        }

        /// <inheritdoc />
        public List<OptionDefinition> Options()
        {
            return OptionTables.RunProfile();
        }

        /// <inheritdoc />
        public async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(a);
            if (a.Positionals.Count < 1) throw new CliUsageException("run-profile needs one of: list, show, validate, resolve.");
            string action = a.Positionals[0];
            string? name = a.Positionals.Count > 1 ? a.Positionals[1] : null;
            if (action == "list")
            {
                if (name != null) throw new CliUsageException("run-profile list takes no name.");
                return await ListAsync(env, token).ConfigureAwait(false);
            }
            if (action != "show" && action != "validate" && action != "resolve") throw new CliUsageException("Unknown run-profile action '" + action + "'. Use list, show, validate or resolve.");
            if (name == null) throw new CliUsageException("run-profile " + action + " needs a file or a name.");
            switch (action)
            {
                case "show":
                    await env.Stdout.WriteLineAsync(RunProfileFiles.ReadText(env, name).TrimEnd()).ConfigureAwait(false);
                    return ExitCodes.Success;
                case "validate":
                    return await ValidateAsync(env, a, name, token).ConfigureAwait(false);
                default:
                    return await ResolveAsync(env, a, name, token).ConfigureAwait(false);
            }
        }

        private static async Task<int> ListAsync(CliEnvironment env, CancellationToken token)
        {
            List<string> own = RunProfileFiles.OwnNames(env);
            foreach (string n in own) await env.Stdout.WriteLineAsync(await LineAsync(env, n, "yours", token).ConfigureAwait(false)).ConfigureAwait(false);
            foreach (string n in RunProfileLibrary.Names.Where(x => !own.Contains(x, StringComparer.Ordinal)))
                await env.Stdout.WriteLineAsync(await LineAsync(env, n, "built in", token).ConfigureAwait(false)).ConfigureAwait(false);
            if (own.Count < 1) await env.Stderr.WriteLineAsync("Your own profiles go in " + RunProfileFiles.Folder(env) + " as <name>.json.").ConfigureAwait(false);
            return ExitCodes.Success;
        }

        private static async Task<string> LineAsync(CliEnvironment env, string name, string source, CancellationToken token)
        {
            // A folder entry is read by its own path, so that a file in the current folder with the same name is not shown instead.
            string text = source == "yours" ? await File.ReadAllTextAsync(Path.Combine(RunProfileFiles.Folder(env), name + ".json"), token).ConfigureAwait(false) : RunProfileLibrary.Text(name)!;
            List<string> problems = new List<string>();
            RunProfile? p = RunProfileJson.TryParse(text, problems);
            return name.PadRight(16) + source.PadRight(10) + (problems.Count > 0 ? "invalid, see 'waffle run-profile validate " + name + "'" : p?.Description ?? "");
        }

        private static async Task<int> ValidateAsync(CliEnvironment env, ParsedArguments a, string name, CancellationToken token)
        {
            string text = RunProfileFiles.ReadText(env, name);
            List<string> problems = new List<string>();
            RunProfile? profile = RunProfileJson.TryParse(text, problems);
            List<string> warnings = new List<string>();
            if (problems.Count < 1 && profile != null)
            {
                try
                {
                    // Names of dimensions, sub-dimensions and templates are checked against the suites.
                    EvaluationRequest request = new EvaluationRequest { Profile = profile, SuiteDirectories = a.GetStrings("--suite-dir").Select(d => env.ResolvePath(d)).ToList() };
                    warnings = (await new WaffleEvaluator().PlanAsync(request, token).ConfigureAwait(false)).Warnings;
                }
                catch (WaffleException e)
                {
                    problems.Add(e.Message);
                }
            }
            foreach (string p in problems) await env.Stdout.WriteLineAsync(p).ConfigureAwait(false);
            if (problems.Count > 0)
            {
                await env.Stderr.WriteLineAsync("Run profile '" + name + "' is invalid: " + problems.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + (problems.Count == 1 ? " problem." : " problems.")).ConfigureAwait(false);
                return ExitCodes.Failure;
            }
            foreach (string w in warnings) await env.Stderr.WriteLineAsync("Warning: " + w).ConfigureAwait(false);
            await env.Stdout.WriteLineAsync("Run profile '" + name + "' is valid.").ConfigureAwait(false);
            return ExitCodes.Success;
        }

        private static async Task<int> ResolveAsync(CliEnvironment env, ParsedArguments a, string name, CancellationToken token)
        {
            RunProfile profile = RunProfileFiles.Load(env, name);
            EvaluationPlan plan;
            try
            {
                EvaluationRequest request = RunOptionsMapper.ToRequest(a, null, profile);
                request.SuiteDirectories = request.SuiteDirectories.Select(d => env.ResolvePath(d)).ToList();
                plan = await new WaffleEvaluator().PlanAsync(request, token).ConfigureAwait(false);
            }
            catch (WaffleConfigurationException e)
            {
                throw new CliUsageException(e.Message);
            }
            bool all = a.GetFlag("--all");
            if (a.GetString("--format") == "json")
            {
                List<ResolvedSettingInfo> rows = plan.Settings.Where(r => all || r.Origin != "default").ToList();
                await env.Stdout.WriteLineAsync(JsonSerializer.Serialize(rows, CliJsonContext.Default.ListResolvedSettingInfo)).ConfigureAwait(false);
            }
            else
            {
                List<string> lines = SettingRows.Lines(plan.Settings, all, "");
                if (lines.Count < 1) lines.Add("Every setting has its default value. Use --all to list them.");
                foreach (string l in lines) await env.Stdout.WriteLineAsync(l).ConfigureAwait(false);
            }
            foreach (string w in plan.Warnings) await env.Stderr.WriteLineAsync("Warning: " + w).ConfigureAwait(false);
            return ExitCodes.Success;
        }
    }
}
