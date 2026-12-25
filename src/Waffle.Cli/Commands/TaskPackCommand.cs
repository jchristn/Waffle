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
    using Waffle.Subjects;
    using Waffle.Subjects.Harness;
    using Waffle.Telemetry;
    using Waffle.Workspaces;

    /// <summary>
    /// waffle pack list|show|validate|convert|run: repository task packs.
    /// </summary>
    public class TaskPackCommand : ICliCommand
    {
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
            string root = Root(env, a);
            string folder = env.ResolvePath(name);
            if (!File.Exists(Path.Combine(folder, TaskPack.ManifestFileName)))
            {
                string inRoot = Path.Combine(root, name);
                bool plain = WorkspacePath.Problem(name) == null;
                if (!plain || !Directory.Exists(inRoot)) throw new WaffleConfigurationException("There is no pack '" + name + "' in " + root + ", and it is not a pack folder. List packs with 'waffle pack list'.");
                folder = inRoot;
            }
            return await TaskPackLoader.LoadAsync(folder, token).ConfigureAwait(false);
        }

        private static async Task<int> ListAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            string root = Root(env, a);
            List<TaskPack> packs = await TaskPackLoader.LoadAllAsync(root, token).ConfigureAwait(false);
            if (packs.Count < 1) await env.Stderr.WriteLineAsync("No packs in " + root + ".").ConfigureAwait(false);
            foreach (TaskPack p in packs)
            {
                string state = p.IsValid ? "" : "  INVALID: " + p.Problems.Count + " problem(s), see 'waffle pack validate " + p.Id + "'";
                await env.Stdout.WriteLineAsync(CliText.Printable(p.Id).PadRight(16) + ("v" + p.Manifest.Version).PadRight(6) + (p.Manifest.Tasks.Count + " tasks").PadRight(10) + CliText.Printable(p.Manifest.Name) + state).ConfigureAwait(false);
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
                }
                if (r.ChecksCouldNotRun != null) await env.Stdout.WriteLineAsync("  the pack's checks could not run: " + CliText.Printable(r.ChecksCouldNotRun)).ConfigureAwait(false);
                foreach (PackProblem p in r.Problems) await env.Stdout.WriteLineAsync("  error: " + CliText.Printable(p.ToString())).ConfigureAwait(false);
                good = good && r.Valid && (r.Complete || !a.GetFlag("--require-complete"));
                await env.Stdout.WriteLineAsync((r.Valid ? r.Complete ? "VALID " : "VALID SO FAR " : "INVALID ") + CliText.Printable(r.Pack) + " " + r.ContentHash).ConfigureAwait(false);
            }
            if (!allow && results.Any(r => r.Tasks.Any(t => t.Skipped)))
                await env.Stderr.WriteLineAsync("Tasks that run commands were skipped. Review them with 'waffle pack show <pack>', then pass --allow-commands.").ConfigureAwait(false);
            return good ? ExitCodes.Success : ExitCodes.Failure;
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
                IEpisodeSubject? agent = subject as IEpisodeSubject;
                if (agent == null) throw new CliUsageException("pack run needs an agent that can edit files. Use --access harness --harness <name>.");
                if (!await HarnessConfirmation.ConfirmAsync(env, a, spec.Harness, request.Workspaces is LocalWorkspaceProvider local && local.RootDirectory != null ? local.RootDirectory : Path.GetTempPath(), "run a real agent with real tools", token).ConfigureAwait(false)) return ExitCodes.Canceled;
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
                    if (output != null)
                    {
                        string json = JsonSerializer.Serialize(result, PackJsonContext.Default.PackEvaluation) + "\n";
                        if (output == "-") await env.Stdout.WriteAsync(json).ConfigureAwait(false);
                        else await File.WriteAllTextAsync(env.ResolvePath(output), json, new UTF8Encoding(false), token).ConfigureAwait(false);
                    }
                    await (output == "-" ? env.Stderr : env.Stdout).WriteAsync(PackResultText.Result(result)).ConfigureAwait(false);
                    await TraceFiles.AnnounceAsync(env, sink, false).ConfigureAwait(false);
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
