namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Workspaces;

    /// <summary>
    /// Runs the commands of a pack in a workspace. Thread safe (stateless).
    /// </summary>
    internal static class PackCommandRunner
    {
        private const int _OutputChars = 4000;

        /// <summary>
        /// Run commands in order and stop at the first that does not do what was expected.
        /// </summary>
        /// <returns>The command that stopped it, or null when all passed.</returns>
        internal static async Task<PackCommandOutcome?> RunAllAsync(TaskPack pack, IReadOnlyList<PackCommand> commands, IWorkspace workspace, List<PackCommandOutcome> outcomes, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(commands);
            ArgumentNullException.ThrowIfNull(outcomes);
            foreach (PackCommand command in commands)
            {
                PackCommandOutcome outcome = await RunAsync(pack, command, command.TimeoutSeconds, workspace, token).ConfigureAwait(false);
                outcomes.Add(outcome);
                if (!outcome.Passed) return outcome;
            }
            return null;
        }

        /// <summary>
        /// Look for tools.
        /// </summary>
        /// <returns>What is missing, one line per tool, by tool name.</returns>
        internal static async Task<Dictionary<string, string>> ProbeAsync(TaskPack pack, IEnumerable<PackTool> tools, IWorkspace workspace, int timeoutSeconds, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(tools);
            Dictionary<string, string> missing = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (PackTool tool in tools)
            {
                PackCommandOutcome outcome = await RunAsync(pack, tool.Probe, timeoutSeconds, workspace, token).ConfigureAwait(false);
                if (outcome.Passed) continue;
                string detail = outcome.TimedOut ? "no answer within " + timeoutSeconds + " seconds" : FirstLine(outcome.Output) ?? "exit code " + outcome.ExitCode;
                missing[tool.Name] = tool.Name + (String.IsNullOrWhiteSpace(tool.Hint) ? "" : " (" + tool.Hint + ")") + ": " + detail;
            }
            return missing;
        }

        internal static string Describe(PackCommandOutcome outcome)
        {
            ArgumentNullException.ThrowIfNull(outcome);
            if (!outcome.Started) return "could not start: " + outcome.Command;
            if (outcome.TimedOut) return "ran out of time: " + outcome.Command;
            return "exit code " + outcome.ExitCode + (outcome.ExpectedExitCode == 0 ? "" : " instead of " + outcome.ExpectedExitCode) + ": " + outcome.Command;
        }

        /// <summary>
        /// Whether a command failed because this computer lacks the program. A missing file inside the workspace is not
        /// that: the subject may have deleted it.
        /// </summary>
        internal static bool ProgramMissing(PackCommandOutcome outcome, IReadOnlyList<PackCommand> commands)
        {
            ArgumentNullException.ThrowIfNull(outcome);
            ArgumentNullException.ThrowIfNull(commands);
            return !outcome.Started && commands.Any(c => c.ToString() == outcome.Command && !c.Executable.Contains('/') && !c.Executable.Contains('\\'));
        }

        private static async Task<PackCommandOutcome> RunAsync(TaskPack pack, PackCommand command, int timeoutSeconds, IWorkspace workspace, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(pack);
            ArgumentNullException.ThrowIfNull(workspace);
            token.ThrowIfCancellationRequested();
            WorkspaceCommand run = new WorkspaceCommand(command.Executable, command.Arguments) { TimeoutSeconds = timeoutSeconds, Environment = new Dictionary<string, string>(pack.Manifest.Environment, StringComparer.Ordinal) };
            WorkspaceCommandResult result;
            try
            {
                result = await PackRecorder.RunAsync(workspace, run, token).ConfigureAwait(false);
            }
            catch (WorkspacePathException ex)
            {
                // The subject replaced a program inside the workspace with a link that leaves it.
                result = new WorkspaceCommandResult { Started = false, ExitCode = -1, StandardError = ex.Message };
            }
            return new PackCommandOutcome
            {
                Command = command.ToString(),
                ExpectedExitCode = command.ExpectedExitCode,
                ExitCode = result.ExitCode,
                Started = result.Started,
                TimedOut = result.TimedOut,
                Passed = result.Started && !result.TimedOut && result.ExitCode == command.ExpectedExitCode,
                Output = PackOutput.Tail(result.StandardOutput + (result.StandardOutput.Length > 0 && result.StandardError.Length > 0 && !result.StandardOutput.EndsWith('\n') ? "\n" : "") + result.StandardError, _OutputChars),
                DurationMs = result.DurationMs
            };
        }

        private static string? FirstLine(string text)
        {
            return text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0);
        }
    }
}
