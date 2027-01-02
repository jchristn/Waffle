namespace Waffle.Subjects.Harness
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Serialization;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// Rebuilds the file tool calls of a harness turn from the sandbox diff. A harness edits files with its own tools,
    /// which leave no line in .waffle/commands.log, so without this a check such as "write_file called at least 4 times"
    /// could never pass for a harness subject. Thread safe (stateless).
    /// </summary>
    public static class SandboxToolCalls
    {
        /// <summary>
        /// Result of a call that was rebuilt from the files. Such calls stand after all commands of their turn, because the order is not known.
        /// </summary>
        internal const string Rebuilt = "ok";

        /// <summary>
        /// One write_file call (arguments path and content) for each file added or changed between the snapshots, and
        /// one delete_path call (argument path) for each file removed, in path order. A call is produced only for a
        /// tool the case offers; the other changes are left to the diff checks.
        /// </summary>
        /// <param name="before">Snapshot before the turn. Not null.</param>
        /// <param name="after">Snapshot after the turn. Not null.</param>
        /// <param name="environment">The case's tool environment. Not null.</param>
        /// <param name="turn">Turn index for the records.</param>
        /// <returns>Records, with Step 0; the caller numbers them.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static List<ToolCallRecord> FromDiff(Dictionary<string, string> before, Dictionary<string, string> after, ToolEnvironment environment, int turn)
        {
            Guard.NoNullValues(before, nameof(before));
            Guard.NoNullValues(after, nameof(after));
            ArgumentNullException.ThrowIfNull(environment);
            List<string> tools = environment.Tools ?? new List<string>();
            bool writes = tools.Contains(StandardTools.WriteFile);
            bool deletes = tools.Contains(StandardTools.DeletePath);
            List<ToolCallRecord> ret = new List<ToolCallRecord>();
            IEnumerable<string> paths = before.Keys.Concat(after.Keys).Distinct(StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal);
            foreach (string path in paths)
            {
                string? old;
                string? now;
                bool had = before.TryGetValue(path, out old);
                bool has = after.TryGetValue(path, out now);
                if (has && (!had || !String.Equals(old, now, StringComparison.Ordinal)))
                {
                    if (!writes) continue;
                    StringBuilder json = new StringBuilder();
                    json.Append("{\"path\":").Append(Quote(path)).Append(",\"content\":").Append(Quote(now ?? "")).Append('}');
                    ret.Add(new ToolCallRecord { Turn = Guard.AtLeastZero(turn), Name = StandardTools.WriteFile, ArgumentsJson = json.ToString(), Result = Rebuilt });
                }
                else if (had && !has)
                {
                    if (!deletes) continue;
                    ret.Add(new ToolCallRecord { Turn = Guard.AtLeastZero(turn), Name = StandardTools.DeletePath, ArgumentsJson = "{\"path\":" + Quote(path) + "}", Result = Rebuilt });
                }
            }
            return ret;
        }

        private static string Quote(string value)
        {
            return System.Text.Json.JsonSerializer.Serialize(value, WaffleJsonContext.Default.String);
        }
    }
}
