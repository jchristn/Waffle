namespace Test.Shared.Server.Docs
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// The settings table of <c>docs/SERVER.md</c>, and the names of settings in other documents.
    /// </summary>
    internal static class SettingsDocument
    {
        private const string _Begin = "<!-- settings:begin -->";
        private const string _End = "<!-- settings:end -->";
        private static readonly Regex _Variable = new Regex("WAFFLE_[A-Z0-9_]*[A-Z0-9]", RegexOptions.CultureInvariant);
        private static readonly Regex _Setting = new Regex("`([a-z][A-Za-z]*)\\.([a-z][A-Za-z]*)`", RegexOptions.CultureInvariant);

        // Variables of the tool, the runner, the dashboard, the Docker stack and the tests.
        private static readonly string[] _Others = new string[]
        {
            "WAFFLE_SETTINGS", "WAFFLE_API_KEY", "WAFFLE_JUDGE_API_KEY", "WAFFLE_CONFIG_DIR", "WAFFLE_RUNNER_TOKEN", "WAFFLE_KEY",
            "WAFFLE_API_URL", "WAFFLE_API_UPSTREAM",
            "WAFFLE_BIND_ADDRESS", "WAFFLE_SERVER_PORT", "WAFFLE_DASHBOARD_PORT", "WAFFLE_GRAFANA_PORT", "WAFFLE_PROMETHEUS_PORT", "WAFFLE_TEMPO_PORT", "WAFFLE_LOKI_PORT",
            "WAFFLE_GRAFANA_USER", "WAFFLE_GRAFANA_PASSWORD", "WAFFLE_GRAFANA_SIGN_IN", "WAFFLE_IMAGE_TAG",
            "WAFFLE_SCREENSHOTS", "WAFFLE_UPDATE_API_DOCS", "WAFFLE_UPDATE_BASELINE", "WAFFLE_UPDATE_TELEMETRY", "WAFFLE_UPDATE_SETTINGS_DOC", "WAFFLE_TEST_POSTGRES", "WAFFLE_TEST_REQUIRE_POSTGRES"
        };

        /// <summary>
        /// Table of every setting, one part for each group.
        /// </summary>
        /// <returns>Markdown.</returns>
        internal static string Table()
        {
            ServerSettings defaults = new ServerSettings();
            StringBuilder ret = new StringBuilder();
            foreach (IGrouping<string, SettingDefinition> group in SettingsCatalog.All.GroupBy(s => s.Group))
            {
                ret.Append("\n### Settings of `" + group.Key + "`\n\n| Setting | Default | Limits | Applies | Meaning |\n|---|---|---|---|---|\n");
                foreach (SettingDefinition setting in group)
                {
                    string? value = setting.Get(defaults);
                    ret.Append("| `" + setting.Name + "` | " + (String.IsNullOrEmpty(value) ? "empty" : "`" + value.Replace(",", ", ", StringComparison.Ordinal) + "`") + " | " + Limits(setting) + " | " + (setting.Live ? "at once" : "after a restart") + " | " + setting.Description + (setting.Secret ? " Secret: the API never returns it." : "") + " |\n");
                }
            }
            return ret.Append('\n').ToString();
        }

        /// <summary>
        /// The text between the two marks.
        /// </summary>
        /// <param name="document">Document.</param>
        /// <returns>Text.</returns>
        internal static string Read(string document)
        {
            ArgumentNullException.ThrowIfNull(document);
            int begin = document.IndexOf(_Begin, StringComparison.Ordinal);
            int end = document.IndexOf(_End, StringComparison.Ordinal);
            if (begin < 0 || end < begin) throw new InvalidOperationException("The marks around the settings table are missing.");
            return document.Substring(begin + _Begin.Length + 1, end - begin - _Begin.Length - 1);
        }

        /// <summary>
        /// Replace the text between the two marks.
        /// </summary>
        /// <param name="document">Document.</param>
        /// <param name="table">New text.</param>
        /// <returns>Document.</returns>
        internal static string Write(string document, string table)
        {
            ArgumentNullException.ThrowIfNull(table);
            Read(document);
            return document.Substring(0, document.IndexOf(_Begin, StringComparison.Ordinal) + _Begin.Length + 1) + table + document.Substring(document.IndexOf(_End, StringComparison.Ordinal));
        }

        /// <summary>
        /// Variables and settings in a document that do not exist.
        /// </summary>
        /// <param name="text">Document.</param>
        /// <returns>Names.</returns>
        internal static List<string> Unknown(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            HashSet<string> variables = SettingsCatalog.All.Select(s => s.EnvironmentVariable).Concat(_Others).ToHashSet(StringComparer.Ordinal);
            HashSet<string> groups = SettingsCatalog.All.Select(s => s.Group).ToHashSet(StringComparer.Ordinal);
            IEnumerable<string> settings = _Setting.Matches(text).Where(m => groups.Contains(m.Groups[1].Value)).Select(m => m.Groups[1].Value + "." + m.Groups[2].Value).Where(n => SettingsCatalog.Find(n) == null);
            return _Variable.Matches(text).Select(m => m.Value).Where(v => !variables.Contains(v)).Concat(settings).Distinct().ToList();
        }

        private static string Limits(SettingDefinition setting)
        {
            if (setting.AllowedValues.Count > 0) return String.Join(", ", setting.AllowedValues.Select(v => "`" + v + "`"));
            if (setting.Type == "boolean") return "`true`, `false`";
            if (setting.Minimum == null || setting.Maximum == null) return setting.Type;
            return setting.Minimum.Value.ToString("N0", CultureInfo.InvariantCulture) + " to " + setting.Maximum.Value.ToString("N0", CultureInfo.InvariantCulture);
        }
    }
}
