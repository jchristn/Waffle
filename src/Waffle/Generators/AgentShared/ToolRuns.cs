namespace Waffle.Generators.AgentShared
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Subjects.Harness;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// Tells whether the last run of a tool still says something about a file.
    /// </summary>
    public static class ToolRuns
    {
        /// <summary>
        /// Whether the last run of a tool succeeded and came after the last change of a file. The edits of a harness are rebuilt from
        /// the files after each turn, so a run in the same turn counts as later there.
        /// </summary>
        /// <param name="session">Session. Not null.</param>
        /// <param name="tool">Name of the tool. Empty gives false.</param>
        /// <param name="path">Path of the file. Not null.</param>
        /// <returns>True when the result of the run holds for the file as it is.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static bool IsCurrent(SessionTranscript session, string tool, string path)
        {
            ArgumentNullException.ThrowIfNull(session);
            ArgumentNullException.ThrowIfNull(tool);
            ArgumentNullException.ThrowIfNull(path);
            if (tool.Length < 1) return false;
            List<ToolCallRecord> calls = session.ToolCalls;
            int run = calls.FindLastIndex(c => String.Equals(c.Name, tool, StringComparison.Ordinal));
            if (run < 0 || calls[run].IsError) return false;
            int edit = calls.FindLastIndex(c => !c.IsError && (c.Name == StandardTools.WriteFile || c.Name == StandardTools.DeletePath) && Path(c) == VirtualFileSystem.NormalizePath(path));
            if (edit < run) return true;
            return calls[edit].Result == SandboxToolCalls.Rebuilt && calls[run].Turn >= calls[edit].Turn;
        }

        private static string Path(ToolCallRecord call)
        {
            string? path;
            Dictionary<string, string>? args = SimulatedToolHost.ParseArguments(call.ArgumentsJson);
            return VirtualFileSystem.NormalizePath(args != null && args.TryGetValue("path", out path) ? path : "");
        }
    }
}
