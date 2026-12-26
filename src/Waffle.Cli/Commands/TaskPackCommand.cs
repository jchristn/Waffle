namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Console;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Judging;
    using Waffle.Packs;
    using Waffle.Runner.Execution;
    using Waffle.Subjects;
    using Waffle.Subjects.Harness;
    using Waffle.Telemetry;
    using Waffle.Workspaces;

    /// <summary>
    /// waffle pack list|show|validate|convert|run: repository task packs.
    /// </summary>
    public class TaskPackCommand : ICliCommand
    {
        private const int _TailLines = 10;

        /// <inheritdoc />
        public string Name
        {
            get { return "pack"; }
        }

        /// <inheritdoc />
        public string Summary
        {
            get { return "List, show, validate, convert or run task packs: small repositories with tasks and graders."; }
        }

        /// <inheritdoc />
        public string UsageLine
        {
            get { return "pack list | show <pack> | validate [<pack>...] | convert <folder> <target> | run <pack>[/<task>]... [subject options]"; }
        }

        /// <inheritdoc />
        public int MaxPositionals
        {
            get { return Int32.MaxValue; }
        }

        /// <inheritdoc />
        public List<OptionDefinition> Options()
        {
            return OptionTables.Pack();
        }

        /// <inheritdoc />
        public async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(a);
            string action = a.Positionals.Count > 0 ? a.Positionals[0] : throw new CliUsageException("pack needs one of: list, show, validate, convert, run.");
            List<string> names = a.Positionals.Skip(1).ToList();
            switch (action)
            {
                case "list":
                    if (names.Count > 0) throw new CliUsageException("pack list takes no names; use --packs-dir for another folder.");
                    return await ListAsync(env, a, token).ConfigureAwait(false);
                case "show":
                    if (names.Count != 1) throw new CliUsageException("pack show needs one pack.");
                    return await ShowAsync(env, await FindAsync(env, a, names[0], token).ConfigureAwait(false)).ConfigureAwait(false);
                case "validate":
                    return await ValidateAsync(env, a, names, token).ConfigureAwait(false);
                case "convert":
                    if (names.Count != 2) throw new CliUsageException("pack convert needs a pack folder and a target folder.");
                    return await ConvertAsync(env, a, names[0], names[1], token).ConfigureAwait(false);
                case "run":
                    if (names.Count < 1) throw new CliUsageException("pack run needs at least one pack or pack/task.");
                    return await RunAsync(env, a, names, token).ConfigureAwait(false);
                default:
                    throw new CliUsageException("Unknown pack action '" + action + "'. Use list, show, validate, convert or run.");
            }
        }

        internal static string Root(CliEnvironment env, ParsedArguments a)
        {
            string? given = a.GetString("--packs-dir");
            if (given != null) return env.ResolvePath(given);
            string here = env.ResolvePath("packs");
            return Directory.Exists(here) ? here : Path.Combine(AppContext.BaseDirectory, "packs");
        }

        internal static async Task<TaskPack> FindAsync(CliEnvironment env, ParsedArguments a, string name, CancellationToken token)
        {
            string folder = env.ResolvePath(name);
            if (File.Exists(Path.Combine(folder, TaskPack.ManifestFileName))) return await TaskPackLoader.LoadAsync(folder, token).ConfigureAwait(false);
            List<string> roots = Roots(env, a);
            if (WorkspacePath.Problem(name) == null)
            {
                string? inRoot = roots.Select(r => Path.Combine(r, name)).FirstOrDefault(Directory.Exists);
                if (inRoot != null) return await TaskPackLoader.LoadAsync(inRoot, token).ConfigureAwait(false);
                foreach (string root in roots)
                {
                    // The id of a manifest also names its pack, when only one has it.
                    List<TaskPack> same = (await TaskPackLoader.LoadAllAsync(root, token).ConfigureAwait(false)).Where(p => String.Equals(p.Manifest.Id, name, StringComparison.Ordinal)).ToList();
                    if (same.Count == 1) return same[0];
                    if (same.Count > 1) throw new WaffleConfigurationException("Several packs in " + root + " have the id '" + name + "'. Use the name of a folder: " + String.Join(", ", same.Select(FolderName)) + ".");
                }
            }
            throw new WaffleConfigurationException("There is no pack '" + name + "' in " + String.Join(" or ", roots) + ", and it is not a pack folder. List packs with 'waffle pack list'.");
        }

        // Where names are looked up: --packs-dir alone, or ./packs before the packs that Waffle ships.
        internal static List<string> Roots(CliEnvironment env, ParsedArguments a)
        {
            string first = Root(env, a);
            List<string> ret = new List<string> { first };
            string shipped = Path.Combine(AppContext.BaseDirectory, "packs");
            if (a.GetString("--packs-dir") == null && Path.GetFullPath(first) != Path.GetFullPath(shipped) && Directory.Exists(shipped)) ret.Add(shipped);
            return ret;
        }

        // The name that every pack command accepts.
        internal static string FolderName(TaskPack pack)
        {
            return pack.Directory == null ? pack.Id : Path.GetFileName(Path.TrimEndingDirectorySeparator(pack.Directory));
        }

        private static async Task<int> ListAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            List<TaskPack> packs = new List<TaskPack>();
            foreach (string root in Roots(env, a))
            {
                List<TaskPack> found = await TaskPackLoader.LoadAllAsync(root, token).ConfigureAwait(false);
                if (found.Count < 1) await env.Stderr.WriteLineAsync("No packs in " + root + ".").ConfigureAwait(false);
                // A folder of ./packs comes before a shipped one with its name.
                packs.AddRange(found.Where(f => !packs.Any(p => FolderName(p) == FolderName(f))));
            }
            foreach (TaskPack p in packs)
            {
                string state = p.IsValid ? "" : "  INVALID: " + p.Problems.Count + " problem(s), see 'waffle pack validate " + CliText.Printable(FolderName(p)) + "'";
                if (FolderName(p) != p.Id) state = "  (id " + CliText.Printable(p.Id) + ")" + state;
                await env.Stdout.WriteLineAsync((CliText.Printable(FolderName(p)) + " ").PadRight(16) + ("v" + p.Manifest.Version).PadRight(6) + (p.Manifest.Tasks.Count + " tasks").PadRight(10) + CliText.Printable(p.Manifest.Name) + state).ConfigureAwait(false);
            }
            return ExitCodes.Success;
        }

        private static async Task<int> ShowAsync(CliEnvironment env, TaskPack pack)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(CliText.Printable(pack.Id) + " v" + pack.Manifest.Version + "  " + CliText.Printable(pack.Manifest.Name));
            if (pack.Manifest.Description != null) sb.AppendLine(CliText.Printable(pack.Manifest.Description));
            sb.AppendLine("Content hash: " + pack.ContentHash);
            sb.AppendLine();
            sb.AppendLine("Tasks:");
            foreach (PackTask t in pack.Manifest.Tasks) sb.AppendLine("  " + CliText.Printable(t.Id).PadRight(20) + Camel(t.Grader.Type.ToString()).PadRight(16) + CliText.Printable(t.Title));
            sb.AppendLine();
            sb.Append(CommandList(pack));
            await env.Stdout.WriteAsync(sb.ToString()).ConfigureAwait(false);
            foreach (PackProblem p in pack.Problems) await env.Stderr.WriteLineAsync("  error: " + CliText.Printable(p.ToString())).ConfigureAwait(false);
            return pack.IsValid ? ExitCodes.Success : ExitCodes.Failure;
        }

        private static async Task<int> ValidateAsync(CliEnvironment env, ParsedArguments a, List<string> names, CancellationToken token)
        {
            List<TaskPack> packs = new List<TaskPack>();
            foreach (string name in names) packs.Add(await FindAsync(env, a, name, token).ConfigureAwait(false));
            if (names.Count < 1) packs = await TaskPackLoader.LoadAllAsync(Root(env, a), token).ConfigureAwait(false);
            if (packs.Count < 1) throw new WaffleConfigurationException("No packs in " + Root(env, a) + ".");
            bool allow = a.GetFlag("--allow-commands");
            if (allow) foreach (TaskPack pack in packs) await AnnounceAsync(env, pack).ConfigureAwait(false);

            LocalWorkspaceProvider workspaces = Workspaces(env, a);
            TaskPackEvaluator evaluator = new TaskPackEvaluator { AllowCommands = allow, ValidationConcurrency = a.GetInt("--concurrency") ?? 4 };
            // Packs are independent, so they are checked at the same time and printed in order.
            PackValidationResult[] results = await Task.WhenAll(packs.Select(p => evaluator.ValidatePackAsync(p, workspaces, token))).ConfigureAwait(false);
            bool good = true;
            foreach (PackValidationResult r in results)
            {
                foreach (PackTaskValidation t in r.Tasks)
                {
                    string line = t.Skipped ? "skipped, it runs commands" : t.CouldNotRun != null ? "could not run: " + t.CouldNotRun
                        : "untouched " + Outcome(t.Baseline) + ", reference " + Outcome(t.Reference);
                    await env.Stdout.WriteLineAsync("  " + CliText.Printable(t.Task).PadRight(20) + CliText.Printable(line)).ConfigureAwait(false);
                    // The untouched files must fail, so only the output of the reference says what to repair.
                    if (t.Reference != null && t.Reference.Outcome == TaskOutcomeEnum.Failed)
                        foreach (PackCommandOutcome c in t.Reference.Commands.Where(c => !c.Passed)) await WriteTailAsync(env, c.Output).ConfigureAwait(false);
                }
                if (r.ChecksCouldNotRun != null) await env.Stdout.WriteLineAsync("  the pack's checks could not run: " + CliText.Printable(r.ChecksCouldNotRun)).ConfigureAwait(false);
                foreach (PackProblem p in r.Problems)
                {
                    // The message of a failed check has the output of its command from the second line on.
                    string[] parts = p.ToString().Split('\n', 2);
                    await env.Stdout.WriteLineAsync("  error: " + CliText.Printable(parts[0].TrimEnd())).ConfigureAwait(false);
                    if (parts.Length > 1) await WriteTailAsync(env, parts[1]).ConfigureAwait(false);
                }
                good = good && r.Valid && (r.Complete || !a.GetFlag("--require-complete"));
                await env.Stdout.WriteLineAsync((r.Valid ? r.Complete ? "VALID " : "VALID SO FAR " : "INVALID ") + CliText.Printable(r.Pack) + " " + r.ContentHash).ConfigureAwait(false);
            }
            if (!allow && results.Any(r => r.Tasks.Any(t => t.Skipped)))
                await env.Stderr.WriteLineAsync("Tasks that run commands were skipped. Review them with 'waffle pack show <pack>', then pass --allow-commands.").ConfigureAwait(false);
            return good ? ExitCodes.Success : ExitCodes.Failure;
        }

        // The last lines of what a failed command wrote.
        private static async Task WriteTailAsync(CliEnvironment env, string output)
        {
            List<string> lines = output.Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0).ToList();
            if (lines.Count < 1) await env.Stdout.WriteLineAsync("    (the command wrote nothing)").ConfigureAwait(false);
            if (lines.Count > _TailLines) await env.Stdout.WriteLineAsync("    ... " + (lines.Count - _TailLines) + " earlier lines").ConfigureAwait(false);
            foreach (string line in lines.TakeLast(_TailLines)) await env.Stdout.WriteLineAsync("    | " + CliText.Printable(line)).ConfigureAwait(false);
        }

        private static async Task<int> ConvertAsync(CliEnvironment env, ParsedArguments a, string source, string target, CancellationToken token)
        {
            PackConversionOptions options = new PackConversionOptions { Verdicts = (a.GetString("--verdicts") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList() };
            PackConversionResult r = await TaskPackConverter.ConvertAsync(env.ResolvePath(source), env.ResolvePath(target), options, token).ConfigureAwait(false);
            await env.Stdout.WriteLineAsync("Wrote " + r.Directory).ConfigureAwait(false);
            await env.Stdout.WriteLineAsync("Fields that could not be mapped: " + r.Unmapped.Count(f => !f.Ignored)).ConfigureAwait(false);
            foreach (PackUnmappedField f in r.Unmapped.Where(f => !f.Ignored)) await env.Stdout.WriteLineAsync("  " + CliText.Printable(f.Path + " = " + f.Value + "  (" + f.Note + ")")).ConfigureAwait(false);
            foreach (PackUnmappedField f in r.Unmapped.Where(f => f.Ignored)) await env.Stdout.WriteLineAsync("  left out on purpose: " + CliText.Printable(f.Path + " = " + f.Value + "  (" + f.Note + ")")).ConfigureAwait(false);
            foreach (PackProblem p in r.Problems) await env.Stdout.WriteLineAsync("  to do: " + CliText.Printable(p.ToString())).ConfigureAwait(false);
            return ExitCodes.Success;
        }

        private static async Task<int> RunAsync(CliEnvironment env, ParsedArguments a, List<string> names, CancellationToken token)
        {
            string? trace = TraceFiles.FilePath(env, a);
            OutputTargets.Check(env, a, "--output", "--trace");
            PackSelection selection = await PackSelection.LoadAsync(env, a, names, token).ConfigureAwait(false);
            PackEvaluationRequest request = new PackEvaluationRequest { Workspaces = Workspaces(env, a), Packs = selection.Packs, Tasks = selection.Tasks };

            string? profile = a.GetString("--run-profile");
            if (profile != null) request.Profile = await RunProfileJson.ReadFileAsync(env.ResolvePath(profile), token).ConfigureAwait(false);
            request.Settings = new RunSettings { Trials = a.GetInt("--trials"), Concurrency = a.GetInt("--concurrency"), TrialTimeoutSeconds = a.GetInt("--trial-timeout") };

            foreach (TaskPack p in request.Packs) await AnnounceAsync(env, p).ConfigureAwait(false);
            bool allow = a.GetFlag("--allow-commands");
            if (!allow && selection.RunsCommands)
                throw new CliUsageException("These packs run the commands above on this computer. Review them, then pass --allow-commands.");

            SubjectSpec spec = SubjectResolver.ResolveSpec(env, a);
            SubjectBuildResult built = SubjectResolver.Build(env, spec);
            using (ISubject subject = built.Subject!)
            {
                bool command = String.Equals(spec.Access, "command", StringComparison.Ordinal);
                // Disposes the subject a second time, which does nothing.
                IEpisodeSubject? agent = subject as IEpisodeSubject ?? (command ? new RunnerCommandAgent(subject) : null);
                if (agent == null) throw new CliUsageException("pack run needs an agent that can edit files. Use --access harness --harness <name>, or --access command --command <file>.");
                if (!await HarnessConfirmation.ConfirmAsync(env, a, command ? spec.Command : spec.Harness, request.Workspaces is LocalWorkspaceProvider local && local.RootDirectory != null ? local.RootDirectory : Path.GetTempPath(), command ? "run once per trial with your account" : "run a real agent with real tools", token, spec.Access).ConfigureAwait(false)) return ExitCodes.Canceled;
                List<string> secrets = new List<string>(built.SecretValues);
                using (SubjectJudge? judge = SubjectResolver.BuildJudge(env, a, spec.Model, secrets))
                {
                    request.SecretValues = secrets;
                    JsonLinesTelemetrySink? sink = TraceFiles.Create(trace, false);
                    if (sink != null)
                    {
                        if (subject is HarnessSubject harness) await harness.DetectVersionAsync(token).ConfigureAwait(false);
                        request.Telemetry = TraceFiles.Options(a);
                        request.TelemetrySink = sink;
                        request.Labels = TraceFiles.Labels();
                    }
                    TaskPackEvaluator evaluator = new TaskPackEvaluator { AllowCommands = allow, Judge = judge };
                    PackEvaluation result = await evaluator.EvaluatePacksAsync(request, agent, token).ConfigureAwait(false);
                    string? output = a.GetString("--output");
                    bool lost = false;
                    if (output != null)
                    {
                        string json = JsonSerializer.Serialize(result, PackJsonContext.Default.PackEvaluation) + "\n";
                        lost = !await OutputFiles.TryWriteAsync(env, "--output", output, json, new List<string>()).ConfigureAwait(false);
                        if (lost && output != "-")
                        {
                            await env.Stderr.WriteLineAsync("The JSON result goes to stdout instead.").ConfigureAwait(false);
                            await env.Stdout.WriteAsync(json).ConfigureAwait(false);
                        }
                    }
                    await (output == "-" || lost ? env.Stderr : env.Stdout).WriteAsync(PackResultText.Result(result)).ConfigureAwait(false);
                    await TraceFiles.AnnounceAsync(env, sink, false).ConfigureAwait(false);
                    if (lost) return ExitCodes.Failure;
                    return result.Complete ? ExitCodes.Success : ExitCodes.Incomplete;
                }
            }
        }

        internal static async Task AnnounceAsync(CliEnvironment env, TaskPack pack)
        {
            await env.Stderr.WriteAsync("Pack " + CliText.Printable(pack.Id) + " v" + pack.Manifest.Version + ", content hash " + pack.ContentHash + "\n" + CommandList(pack)).ConfigureAwait(false);
            await env.Stderr.FlushAsync().ConfigureAwait(false);
        }

        private static string CommandList(TaskPack pack)
        {
            StringBuilder sb = new StringBuilder();
            List<string> commands = pack.Commands();
            sb.AppendLine(commands.Count < 1 ? "Commands: none" : "Commands:");
            foreach (string c in commands) sb.AppendLine("  " + CliText.Printable(c));
            if (commands.Count > 0 && pack.Manifest.Environment.Count > 0)
            {
                sb.AppendLine("Environment:");
                foreach (string name in pack.Manifest.Environment.Keys.OrderBy(k => k, StringComparer.Ordinal)) sb.AppendLine("  " + CliText.Printable(name + "=" + pack.Manifest.Environment[name]));
            }
            return sb.ToString();
        }

        internal static LocalWorkspaceProvider Workspaces(CliEnvironment env, ParsedArguments a)
        {
            string? root = a.GetString("--workspace-dir");
            return new LocalWorkspaceProvider { RootDirectory = root == null ? null : env.ResolvePath(root), Keep = a.GetFlag("--keep-workspaces") };
        }

        private static string Outcome(TaskResult? r)
        {
            return r == null ? "not tried" : Camel(r.Outcome.ToString()) + (r.Summary.Length > 0 ? " (" + r.Summary + ")" : "");
        }

        private static string Camel(string name)
        {
            return Char.ToLowerInvariant(name[0]) + name.Substring(1);
        }
    }
}
