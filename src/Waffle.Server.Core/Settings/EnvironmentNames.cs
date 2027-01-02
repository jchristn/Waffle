namespace Waffle.Server.Core.Settings
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// The environment variables whose names start with <c>WAFFLE_</c>, to notice a misspelled one. Thread safe.
    /// </summary>
    public static class EnvironmentNames
    {
        private const string _Prefix = "WAFFLE_";

        /// <summary>
        /// Variables that are not settings of the server: those of the tool, the runner, the dashboard, the scripts, the
        /// Docker stack and the tests.
        /// </summary>
        public static IReadOnlyList<string> Others { get; } = new List<string>
        {
            "WAFFLE_SETTINGS", "WAFFLE_API_KEY", "WAFFLE_JUDGE_API_KEY", "WAFFLE_CONFIG_DIR", "WAFFLE_RUNNER_TOKEN", "WAFFLE_KEY",
            "WAFFLE_API_URL", "WAFFLE_API_UPSTREAM", "WAFFLE_MOCK_PORT", "WAFFLE_E2E_PORT",
            "WAFFLE_BIND_ADDRESS", "WAFFLE_SERVER_PORT", "WAFFLE_DASHBOARD_PORT", "WAFFLE_GRAFANA_PORT", "WAFFLE_PROMETHEUS_PORT", "WAFFLE_TEMPO_PORT", "WAFFLE_LOKI_PORT",
            "WAFFLE_GRAFANA_USER", "WAFFLE_GRAFANA_PASSWORD", "WAFFLE_GRAFANA_SIGN_IN", "WAFFLE_IMAGE_TAG",
            "WAFFLE_PACKAGE_ID", "WAFFLE_TFM", "WAFFLE_PLATFORM", "WAFFLE_TOOLS_DIR", "WAFFLE_SCRIPT_ARGS", "WAFFLE_ORIGINAL_PATH", "WAFFLE_ORIGINAL_DOTNET_ROOT", "WAFFLE_PATH_CHANGED", "WAFFLE_PROFILE_BEGIN", "WAFFLE_PROFILE_END",
            "WAFFLE_SCREENSHOTS", "WAFFLE_UPDATE_API_DOCS", "WAFFLE_UPDATE_BASELINE", "WAFFLE_UPDATE_TELEMETRY", "WAFFLE_UPDATE_TEST_LIST", "WAFFLE_UPDATE_SETTINGS_DOC", "WAFFLE_TEST_POSTGRES", "WAFFLE_TEST_REQUIRE_POSTGRES",
            "WAFFLE_TELEMETRY_MEASURE", "WAFFLE_FAKE_HARNESS",
            "WAFFLE_SERVER", "WAFFLE_DOWNLOAD_URL", "WAFFLE_TEST_SERVICE"
        };

        /// <summary>
        /// Every known name, those of the settings first.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = SettingsCatalog.All.Select(s => s.EnvironmentVariable).Concat(Others).ToList();

        /// <summary>
        /// Describe the variables that nothing reads. The values are not looked at.
        /// </summary>
        /// <param name="names">Names of the variables that are set.</param>
        /// <returns>One sentence for each unknown name, in the order of the names.</returns>
        public static List<string> Warnings(IEnumerable<string> names)
        {
            Require.NotNull(names, nameof(names));
            // Windows ignores the case of these names, the other systems do not.
            StringComparer comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
            HashSet<string> known = All.ToHashSet(comparer);
            return names.Where(n => n != null && n.StartsWith(_Prefix, StringComparison.OrdinalIgnoreCase) && !known.Contains(n)).Distinct(comparer).OrderBy(n => n, StringComparer.Ordinal).Select(name =>
            {
                string shown = Printable(name);
                string? near = NearestName.Find(name.ToUpperInvariant(), All, _Prefix.Length);
                return "Nothing reads the environment variable " + shown + "." + (near == null ? "" : " Did you mean " + near + "?");
            }).ToList();
        }

        private static string Printable(string name)
        {
            string ret = new string(name.Select(c => c < 0x20 || c > 0x7e ? '?' : c).ToArray());
            return ret.Length > 128 ? ret.Substring(0, 128) + "..." : ret;
        }
    }
}
