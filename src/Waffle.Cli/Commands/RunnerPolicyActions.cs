namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Exceptions;
    using Waffle.Packs;
    using Waffle.Runner.Policy;
    using Waffle.Subjects.Harness;

    /// <summary>
    /// waffle runner allow and deny: edit the local policy.
    /// </summary>
    internal static class RunnerPolicyActions
    {
        internal static async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, string folder, bool allow, CancellationToken token)
        {
            string verb = allow ? "allow" : "deny";
            if (a.Positionals.Count < 3) throw new CliUsageException("Use: waffle runner " + verb + " harness|command|pack|key|endpoint <name>.");
            string kind = a.Positionals[1];
            string name = a.Positionals[2].Trim();
            RunnerPolicyStore store = new RunnerPolicyStore(folder);
            RunnerPolicy policy = store.Load();
            string text;
            try
            {
                switch (kind)
                {
                    case "harness":
                        RunnerCommand.Accept(a, 3, allow ? new string[] { "--harness-path", "--harness-arg", "--harness-config-dir", "--harness-env", "--harness-clean-env" } : Array.Empty<string>());
                        text = allow ? AllowHarness(env, a, policy, name) : Removed(policy.Harnesses.RemoveAll(h => String.Equals(h.Name, name, StringComparison.OrdinalIgnoreCase)), kind, name);
                        break;
                    case "command":
                        RunnerCommand.Accept(a, 3, allow ? new string[] { "--command", "--command-arg", "--command-input", "--command-output", "--command-output-path" } : Array.Empty<string>());
                        text = allow ? AllowCommand(env, a, policy, name) : Removed(policy.Commands.RemoveAll(c => String.Equals(c.Name, name, StringComparison.Ordinal)), kind, name);
                        break;
                    case "pack":
                        RunnerCommand.Accept(a, 3);
                        text = allow ? await AllowPackAsync(env, policy, name, token).ConfigureAwait(false) : DenyPack(env, policy, name);
                        break;
                    case "key":
                        RunnerCommand.Accept(a, 3, allow ? new string[] { "--host" } : Array.Empty<string>());
                        text = allow ? AllowKey(a, policy, name) : Removed(policy.Keys.RemoveAll(k => String.Equals(k.Variable, name, StringComparison.Ordinal)), kind, name);
                        break;
                    case "endpoint":
                        RunnerCommand.Accept(a, 3);
                        text = allow ? AllowEndpoint(policy, name) : DenyEndpoint(policy, name);
                        break;
                    default:
                        throw new CliUsageException("'" + kind + "' cannot be " + (allow ? "allowed" : "denied") + ". Use harness, command, pack, key or endpoint.");
                }
            }
            catch (ArgumentException ex)
            {
                throw new CliUsageException(ex.Message.Split(" (Parameter", 2)[0]);
            }
            store.Save(policy);
            await env.Stdout.WriteLineAsync(text).ConfigureAwait(false);
            return ExitCodes.Success;
        }

        private static string Removed(int count, string kind, string name)
        {
            if (count < 1) throw new WaffleConfigurationException("No " + kind + " '" + name + "' was allowed.");
            return "The " + kind + " '" + name + "' is no longer allowed. Runs that already started are not stopped.";
        }

        private static string AllowHarness(CliEnvironment env, ParsedArguments a, RunnerPolicy policy, string name)
        {
            IHarnessAdapter? adapter = HarnessAdapterRegistry.Find(name);
            if (adapter == null) throw new WaffleConfigurationException("Unknown harness '" + name + "'. Known: " + String.Join(", ", HarnessAdapterRegistry.All.Select(h => h.Name)) + ".");
            RunnerHarnessRule rule = new RunnerHarnessRule
            {
                Name = adapter.Name,
                ExecutablePath = a.GetString("--harness-path") is string path ? ExistingFile(env, path) : null,
                Arguments = a.GetStrings("--harness-arg"),
                ConfigDirectory = a.GetString("--harness-config-dir") is string config ? env.ResolvePath(config) : null,
                Environment = a.GetStrings("--harness-env"),
                CleanEnvironment = a.GetFlag("--harness-clean-env")
            };
            policy.Harnesses.RemoveAll(h => String.Equals(h.Name, rule.Name, StringComparison.OrdinalIgnoreCase));
            policy.Harnesses = new List<RunnerHarnessRule>(policy.Harnesses) { rule };
            return "The server may now run the harness '" + rule.Name + "' with your account. It works in a temporary folder, but it can read what you can read.";
        }

        private static string AllowCommand(CliEnvironment env, ParsedArguments a, RunnerPolicy policy, string name)
        {
            string file = a.GetString("--command") ?? throw new CliUsageException("--command <file> is required.");
            RunnerCommandRule rule = new RunnerCommandRule
            {
                Name = name,
                // A bare name is looked up on the PATH; anything else must be a file.
                Executable = file.Contains('/', StringComparison.Ordinal) || file.Contains('\\', StringComparison.Ordinal) ? ExistingFile(env, file) : file,
                Arguments = a.GetStrings("--command-arg"),
                Input = a.GetString("--command-input") ?? "stdin",
                Output = a.GetString("--command-output") ?? "text",
                OutputPath = a.GetString("--command-output-path")
            };
            policy.Commands.RemoveAll(c => String.Equals(c.Name, name, StringComparison.Ordinal));
            policy.Commands = new List<RunnerCommandRule>(policy.Commands) { rule };
            return "The server may now run the command '" + name + "', which is " + rule.Executable + ". It cannot change the program or its arguments.";
        }

        private static async Task<string> AllowPackAsync(CliEnvironment env, RunnerPolicy policy, string name, CancellationToken token)
        {
            string path = env.ResolvePath(name);
            TaskPack pack = await TaskPackLoader.LoadAsync(path, token).ConfigureAwait(false);
            if (!pack.IsValid) throw new WaffleConfigurationException("The pack is invalid and was not allowed: " + String.Join("; ", pack.Problems.Take(5)) + ". Check it with: waffle pack validate " + path);
            RunnerPackRule rule = new RunnerPackRule { Name = Path.GetFileName(path.TrimEnd('/', '\\')), Path = path, Sha256 = RunnerPackFiles.Sha256(pack) };
            List<string> commands = pack.Commands();
            policy.Packs.RemoveAll(p => String.Equals(p.Path, path, StringComparison.Ordinal) || String.Equals(p.Sha256, rule.Sha256, StringComparison.Ordinal));
            policy.Packs = new List<RunnerPackRule>(policy.Packs) { rule };
            return "The server may now use the pack '" + rule.Name + "' with content " + rule.Sha256 + ". Allow it again after you change it."
                + (commands.Count < 1 ? " It runs no commands." : " It runs these commands as you:" + String.Concat(commands.Select(c => Environment.NewLine + "  " + Plain(c))));
        }

        // A pack from elsewhere must not move the cursor of the person who reads what it does, or show its text in another
        // order. Such characters are written as their numbers.
        private static string Plain(string text)
        {
            return String.Concat(text.Select(c => Char.IsControl(c) || Char.GetUnicodeCategory(c) is UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator ? "\\u" + ((int)c).ToString("x4", CultureInfo.InvariantCulture) : c.ToString()));
        }

        private static string DenyPack(CliEnvironment env, RunnerPolicy policy, string name)
        {
            string path = env.ResolvePath(name);
            return Removed(policy.Packs.RemoveAll(p => String.Equals(p.Name, name, StringComparison.Ordinal) || String.Equals(p.Sha256, name, StringComparison.Ordinal) || String.Equals(p.Path, path, StringComparison.Ordinal)), "pack", name);
        }

        private static string AllowKey(ParsedArguments a, RunnerPolicy policy, string name)
        {
            List<string> hosts = a.GetStrings("--host");
            if (hosts.Count < 1) throw new CliUsageException("--host <host> is required: the hosts that may receive the key.");
            RunnerKeyRule rule = new RunnerKeyRule { Variable = name, Hosts = hosts };
            RunnerKeyRule? before = policy.FindKey(name);
            if (before != null) rule.Hosts = before.Hosts.Concat(hosts).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            policy.Keys.RemoveAll(k => String.Equals(k.Variable, name, StringComparison.Ordinal));
            policy.Keys = new List<RunnerKeyRule>(policy.Keys) { rule };
            return "The server may now use the key " + name + " with " + String.Join(", ", rule.Hosts) + ". Its value stays on this computer.";
        }

        private static string AllowEndpoint(RunnerPolicy policy, string name)
        {
            if (policy.Endpoints.Contains("*") && name != "*")
                throw new WaffleConfigurationException("Every endpoint is allowed already. To allow only some, first run: waffle runner deny endpoint '*'");
            policy.Endpoints = policy.Endpoints.Where(e => !String.Equals(e, name, StringComparison.OrdinalIgnoreCase)).Append(name).ToList();
            return name == "*" ? "The server may now use every endpoint." : "The server may now use endpoints on " + name + ".";
        }

        private static string DenyEndpoint(RunnerPolicy policy, string name)
        {
            if (policy.Endpoints.Contains("*") && name != "*")
                throw new WaffleConfigurationException("Every endpoint is allowed now, so one cannot be taken out. First run: waffle runner deny endpoint '*', then allow the ones you want.");
            return Removed(policy.Endpoints.RemoveAll(e => String.Equals(e, name, StringComparison.OrdinalIgnoreCase)), "endpoint", name);
        }

        private static string ExistingFile(CliEnvironment env, string path)
        {
            string full = env.ResolvePath(path);
            if (!File.Exists(full)) throw new WaffleConfigurationException("The file " + full + " does not exist.");
            return full;
        }
    }
}
