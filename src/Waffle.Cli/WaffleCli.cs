namespace Waffle.Cli
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Commands;

    /// <summary>
    /// The waffle CLI, runnable in-process: parses the command, dispatches it and maps errors to exit codes
    /// (0 success, 1 error or failed gate, 2 bad usage, 3 incomplete run, 130 canceled).
    /// </summary>
    public static class WaffleCli
    {
        /// <summary>
        /// Run the CLI.
        /// </summary>
        /// <param name="args">Command line arguments. Not null.</param>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="token">Cancellation token (Ctrl+C).</param>
        /// <returns>Exit code.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static async Task<int> RunAsync(string[] args, CliEnvironment env, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(args);
            ArgumentNullException.ThrowIfNull(env);

            if (args.Length == 0)
            {
                if (env.Interactive)
                    return await TuiCommand.LaunchAsync(env, TuiCommand.BuildOptions(env, null), token).ConfigureAwait(false);
                await env.Stderr.WriteAsync(UsageText.General()).ConfigureAwait(false);
                return ExitCodes.Usage;
            }

            if (args.Length > 0 && args[0] != null && args[0].Trim().Contains(' ', StringComparison.Ordinal))
            {
                string[] words = args[0].Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (words.Length > 1 && CommandRegistry.Find(words[0]) != null) args = words.Concat(args.Skip(1)).ToArray();
            }

            string name = args[0];
            if (name == "--help" || name == "-h" || name == "help")
            {
                if (args.Length > 1 && CommandRegistry.Find(args[1]) != null)
                    await env.Stdout.WriteAsync(UsageText.For(CommandRegistry.Find(args[1])!)).ConfigureAwait(false);
                else
                    await env.Stdout.WriteAsync(UsageText.General()).ConfigureAwait(false);
                return ExitCodes.Success;
            }
            if (name == "--version")
            {
                await env.Stdout.WriteLineAsync(VersionText()).ConfigureAwait(false);
                return ExitCodes.Success;
            }

            ICliCommand? command = CommandRegistry.Find(name);
            if (command == null)
            {
                await env.Stderr.WriteLineAsync("Error: Unknown command '" + name + "'. Commands: " + String.Join(", ", CommandRegistry.All().Select(c => c.Name)) + ".").ConfigureAwait(false);
                await env.Stderr.WriteLineAsync("Run 'waffle --help' for a summary of each command.").ConfigureAwait(false);
                return ExitCodes.Usage;
            }

            List<string> rest = args.Skip(1).ToList();
            try
            {
                ParsedArguments parsed = ArgumentParser.Parse(rest, command.Options(), command.MaxPositionals);
                if (parsed.Has("--help"))
                {
                    await env.Stdout.WriteAsync(UsageText.For(command)).ConfigureAwait(false);
                    return ExitCodes.Success;
                }
                return await command.ExecuteAsync(env, parsed, token).ConfigureAwait(false);
            }
            catch (CliUsageException e)
            {
                await env.Stderr.WriteLineAsync("Error: " + CliText.Sentence(e.Message)).ConfigureAwait(false);
                await env.Stderr.WriteLineAsync("Usage: waffle " + command.UsageLine).ConfigureAwait(false);
                await env.Stderr.WriteLineAsync("Run 'waffle " + command.Name + " --help' for all options.").ConfigureAwait(false);
                return ExitCodes.Usage;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                await env.Stderr.WriteLineAsync("Canceled.").ConfigureAwait(false);
                return ExitCodes.Canceled;
            }
            catch (Waffle.Exceptions.WaffleException e)
            {
                await env.Stderr.WriteLineAsync("Error: " + e.Message).ConfigureAwait(false);
                return ExitCodes.Failure;
            }
            catch (System.IO.IOException e)
            {
                await env.Stderr.WriteLineAsync("Error: " + e.Message).ConfigureAwait(false);
                return ExitCodes.Failure;
            }
            catch (UnauthorizedAccessException e)
            {
                await env.Stderr.WriteLineAsync("Error: " + e.Message).ConfigureAwait(false);
                return ExitCodes.Failure;
            }
        }

        /// <summary>
        /// The version line.
        /// </summary>
        /// <returns>Text, for example "waffle 0.1.0".</returns>
        public static string VersionText()
        {
            System.Reflection.AssemblyInformationalVersionAttribute? attr = (System.Reflection.AssemblyInformationalVersionAttribute?)Attribute.GetCustomAttribute(typeof(WaffleEvaluator).Assembly, typeof(System.Reflection.AssemblyInformationalVersionAttribute));
            return "waffle " + (attr != null ? attr.InformationalVersion : "unknown");
        }
    }
}
