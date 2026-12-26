namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Runtime.InteropServices;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Exceptions;
    using Waffle.Runner.Agent;
    using Waffle.Runner.Enrollment;
    using Waffle.Runner.Link;
    using Waffle.Runner.Logging;
    using Waffle.Runner.Policy;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// waffle runner: connect this computer to a Waffle server and decide what the server may ask of it.
    /// </summary>
    public class RunnerCommand : ICliCommand
    {
        private const string _Folder = "--runner-dir";

        /// <inheritdoc />
        public string Name
        {
            get { return "runner"; }
        }

        /// <inheritdoc />
        public string Summary
        {
            get { return "Connect this computer to a Waffle server and decide what the server may run on it."; }
        }

        /// <inheritdoc />
        public string UsageLine
        {
            get { return "runner enroll|run|status|allow|deny|install-service|uninstall-service [options]"; }
        }

        /// <inheritdoc />
        public int MaxPositionals
        {
            get { return 3; }
        }

        /// <inheritdoc />
        public List<OptionDefinition> Options()
        {
            return OptionTables.Runner();
        }

        /// <inheritdoc />
        public async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(a);
            string action = a.Positionals.Count > 0 ? a.Positionals[0] : "";
            string folder = a.GetString(_Folder) is string given ? env.ResolvePath(given) : Path.Combine(Path.GetFullPath(env.ResolveConfigDirectory()), "runner");
            try
            {
                switch (action)
                {
                    case "enroll":
                        Accept(a, 1, "--server", "--token", "--name", "--labels", "--allow-insecure", "--replace");
                        return await EnrollAsync(env, a, folder, token).ConfigureAwait(false);
                    case "run":
                        Accept(a, 1, "--labels", "--max-runs", "--log-file");
                        return await RunAsync(env, a, folder, token).ConfigureAwait(false);
                    case "status":
                        Accept(a, 1, "--json");
                        return await StatusAsync(env, a, folder).ConfigureAwait(false);
                    case "allow":
                    case "deny":
                        return await RunnerPolicyActions.ExecuteAsync(env, a, folder, action == "allow", token).ConfigureAwait(false);
                    case "install-service":
                    case "uninstall-service":
                        Accept(a, 1, "--dry-run");
                        return await RunnerServiceActions.ExecuteAsync(env, a, folder, action == "install-service", token).ConfigureAwait(false);
                    case "":
                        throw new CliUsageException("Say what to do: enroll, run, status, allow, deny, install-service or uninstall-service.");
                    default:
                        throw new CliUsageException("Unknown action '" + action + "'. Use enroll, run, status, allow, deny, install-service or uninstall-service.");
                }
            }
            catch (RunnerProtocolException ex)
            {
                throw new WaffleException(ex.Message + " (" + ex.Code + ")", ex);
            }
        }

        internal static void Accept(ParsedArguments a, int positionals, params string[] options)
        {
            if (a.Positionals.Count > positionals) throw new CliUsageException("Unexpected argument '" + a.Positionals[positionals] + "'.");
            string? extra = a.Given.FirstOrDefault(g => g != _Folder && !options.Contains(g, StringComparer.Ordinal));
            if (extra != null) throw new CliUsageException("Option " + extra + " does not apply to 'runner " + String.Join(" ", a.Positionals.Take(positionals > 1 ? 2 : 1)) + "'.");
        }

        private static List<string>? Labels(ParsedArguments a)
        {
            string? text = a.GetString("--labels");
            if (text == null) return null;
            List<string> labels = text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.Ordinal).ToList();
            if (labels.Count > 64 || labels.Exists(l => l.Length > 64 || l.Any(Char.IsControl))) throw new CliUsageException("Use at most 64 labels of at most 64 characters.");
            return labels;
        }

        private static async Task<int> EnrollAsync(CliEnvironment env, ParsedArguments a, string folder, CancellationToken token)
        {
            string server = a.GetString("--server") ?? throw new CliUsageException("--server <url> is required.");
            string? once = a.GetString("--token") ?? env.GetEnvironmentVariable("WAFFLE_RUNNER_TOKEN");
            if (String.IsNullOrWhiteSpace(once)) throw new CliUsageException("--token <token> is required. The server shows it when you add a runner. WAFFLE_RUNNER_TOKEN works too.");
            once = once.Trim();
            if (once.Length > 512 || once.Any(c => c <= ' ' || c > '~')) throw new CliUsageException("The token is not complete. Copy it again from the server.");
            string name = a.GetString("--name") ?? Environment.MachineName;
            if (name.Trim().Length < 1 || name.Length > 128 || name.Any(Char.IsControl)) throw new CliUsageException("--name must have 1 to 128 characters.");
            List<string>? labels = Labels(a);
            bool insecure = a.GetFlag("--allow-insecure");
            RunnerServerAddress address = new RunnerServerAddress(server, insecure);

            RunnerCredentialStore store = new RunnerCredentialStore(folder);
            if (File.Exists(store.FilePath) && !a.GetFlag("--replace"))
                throw new WaffleConfigurationException("This computer is already enrolled. Add --replace to enroll it again. Unfinished runs of the earlier enrollment will not be delivered.");
            if (new RunnerStatusStore(folder).IsRunning()) throw new WaffleConfigurationException("The runner is running. Stop it before you enroll again.");
            // Find out now that the folder cannot be written, because the token works only once.
            store.Prepare();
            RunnerCredential credential = await new RunnerEnroller().EnrollAsync(address, insecure, once, name, labels, token).ConfigureAwait(false);
            store.Save(credential);
            if (labels != null)
            {
                RunnerPolicyStore policies = new RunnerPolicyStore(folder);
                RunnerPolicy policy = policies.Load();
                policy.Labels = labels;
                policies.Save(policy);
            }
            await env.Stdout.WriteLineAsync("Enrolled as '" + credential.Name + "' (" + credential.RunnerId + ") with " + credential.Server).ConfigureAwait(false);
            if (a.Has("--name") && credential.Name != name) await env.Stdout.WriteLineAsync("The name was given on the server, so --name is not used.").ConfigureAwait(false);
            await env.Stdout.WriteLineAsync("Start it with 'waffle runner run', or keep it running with 'waffle runner install-service'.").ConfigureAwait(false);
            return ExitCodes.Success;
        }

        private static async Task<int> RunAsync(CliEnvironment env, ParsedArguments a, string folder, CancellationToken token)
        {
            string? file = a.GetString("--log-file");
            IRunnerLog log = file == null ? new RunnerConsoleLog(env.Stderr) : new RunnerFileLog(env.ResolvePath(file));
            RunnerAgentOptions options = new RunnerAgentOptions { Folder = folder, Log = log, Environment = env.GetEnvironmentVariable, Labels = Labels(a), MaxRuns = a.GetInt("--max-runs") };
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            using (PosixSignalRegistration terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, context =>
            {
                // Services are stopped with this signal. Without the handler the process would end before it saved its work.
                context.Cancel = true;
                stop.Cancel();
            }))
            using (RunnerAgent agent = new RunnerAgent(options))
            {
                await agent.RunAsync(stop.Token).ConfigureAwait(false);
            }
            return ExitCodes.Success;
        }

        private static async Task<int> StatusAsync(CliEnvironment env, ParsedArguments a, string folder)
        {
            RunnerCredential? credential = new RunnerCredentialStore(folder).Load();
            RunnerStatusStore store = new RunnerStatusStore(folder);
            bool running = store.IsRunning();
            RunnerStatus? status = store.Load();
            RunnerPolicy policy = new RunnerPolicyStore(folder).Load();
            if (a.GetFlag("--json"))
            {
                JsonObject json = new JsonObject
                {
                    ["enrolled"] = credential != null,
                    ["running"] = running,
                    ["name"] = credential?.Name,
                    ["server"] = credential?.Server,
                    ["folder"] = folder,
                    ["lastStatus"] = status == null ? null : JsonNode.Parse(RunnerStatusStore.ToJson(status))
                };
                await env.Stdout.WriteLineAsync(json.ToJsonString(new JsonSerializerOptions { WriteIndented = true })).ConfigureAwait(false);
                return credential == null ? ExitCodes.Failure : ExitCodes.Success;
            }

            if (credential == null)
            {
                if (status?.Code == RunnerErrorCodes.CredentialRevoked) await env.Stdout.WriteLineAsync("The server revoked this runner.").ConfigureAwait(false);
                await env.Stdout.WriteLineAsync("Not enrolled. Run: waffle runner enroll --server <url> --token <one-time token>").ConfigureAwait(false);
                return ExitCodes.Failure;
            }
            List<string> lines = new List<string>
            {
                Line("Runner", credential.Name + " (" + credential.RunnerId + ")"),
                Line("Server", credential.Server),
                Line("Process", running ? "running" + (status == null ? "" : ", process " + status.ProcessId.ToString(CultureInfo.InvariantCulture)) : "not running")
            };
            if (status != null)
            {
                if (running) lines.Add(Line("Link", status.Link.ToString().ToLowerInvariant() + (status.RoundTripMs == null ? "" : ", round trip " + status.RoundTripMs.Value.ToString("0", CultureInfo.InvariantCulture) + " ms") + ", " + Waffle.Cli.Console.ProgressPrinter.Count(status.Reconnects, "reconnect")));
                if (status.Reason != null && status.Link != RunnerLinkStateEnum.Connected) lines.Add(Line("Last problem", status.Reason));
                lines.Add(Line("Unsent", (status.SpoolBytes / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " MiB"));
                foreach (RunnerActiveRun run in status.Runs)
                    lines.Add(Line("Run", run.RunId + " " + (run.Finished ? "finished, being delivered" : run.State.ToString().ToLowerInvariant()) + ", " + run.CompletedTrials.ToString(CultureInfo.InvariantCulture) + " of " + run.TotalTrials.ToString(CultureInfo.InvariantCulture) + " trials"));
            }
            lines.Add(Line("Endpoints", Names(policy.Endpoints)));
            lines.Add(Line("Harnesses", Names(policy.Harnesses.Select(h => h.Name))));
            lines.Add(Line("Commands", Names(policy.Commands.Select(c => c.Name))));
            lines.Add(Line("Packs", Names(policy.Packs.Select(p => p.Name))));
            lines.Add(Line("Keys", Names(policy.Keys.Select(k => k.Variable + " to " + String.Join(" ", k.Hosts)))));
            foreach (string l in lines) await env.Stdout.WriteLineAsync(l).ConfigureAwait(false);
            return ExitCodes.Success;
        }

        private static string Line(string label, string value)
        {
            return label.PadRight(14) + value;
        }

        private static string Names(IEnumerable<string> names)
        {
            string text = String.Join(", ", names);
            return text.Length < 1 ? "none allowed" : text;
        }
    }
}
