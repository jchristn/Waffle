namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Configuration;

    /// <summary>
    /// Prints resolved settings with where each value comes from. Thread safe (stateless).
    /// </summary>
    public static class SettingRows
    {
        /// <summary>
        /// The rows as aligned columns: where, setting, value and origin.
        /// </summary>
        /// <param name="rows">Rows. Not null.</param>
        /// <param name="all">True to include values that are defaults.</param>
        /// <param name="indent">Text before each line.</param>
        /// <returns>Lines, a heading first; empty when there is nothing to show.</returns>
        public static List<string> Lines(IEnumerable<ResolvedSettingInfo> rows, bool all, string indent)
        {
            CliGuard.NotNull(indent, nameof(indent));
            ArgumentNullException.ThrowIfNull(rows);
            List<ResolvedSettingInfo> shown = rows.Where(r => all || r.Origin != "default").ToList();
            if (shown.Count < 1) return new List<string>();
            List<string[]> cells = new List<string[]> { new[] { "Where", "Setting", "Value", "Origin" } };
            cells.AddRange(shown.Select(r => new[] { Where(r), r.Setting, r.Value ?? "not set", r.Origin }));
            int[] widths = new int[3];
            foreach (string[] row in cells) for (int i = 0; i < 3; i++) widths[i] = Math.Max(widths[i], row[i].Length);
            List<string> lines = new List<string>();
            foreach (string[] row in cells)
            {
                StringBuilder sb = new StringBuilder(indent ?? "");
                for (int i = 0; i < 3; i++) sb.Append(row[i].PadRight(widths[i] + 2));
                lines.Add(sb.Append(row[3]).ToString());
            }
            return lines;
        }

        /// <summary>
        /// The value for the whole behavior step.
        /// </summary>
        /// <param name="rows">Rows. Not null.</param>
        /// <param name="setting">Setting name.</param>
        /// <returns>Row, or null.</returns>
        public static ResolvedSettingInfo? Behavior(IEnumerable<ResolvedSettingInfo> rows, string setting)
        {
            CliGuard.NotNull(rows, nameof(rows));
            CliGuard.NotNull(setting, nameof(setting));
            return ResolvedSettingTable.Find(rows, RunStepEnum.Behavior, setting, null, null, null);
        }

        private static string Where(ResolvedSettingInfo r)
        {
            return r.Step + (String.IsNullOrEmpty(r.Scope) ? "" : " " + r.Scope + " " + r.Name);
        }
    }
}
