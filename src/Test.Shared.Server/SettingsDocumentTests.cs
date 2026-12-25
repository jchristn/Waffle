namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Server.Docs;
    using Touchstone.Core;

    /// <summary>
    /// <c>docs/SERVER.md</c> lists every setting, and no document names one that does not exist.
    /// With <c>WAFFLE_UPDATE_SETTINGS_DOC=1</c> the suite writes the table.
    /// </summary>
    public static class SettingsDocumentTests
    {
        private const string _Suite = "ServerSettingsDocument";
        private const string _File = "docs/SERVER.md";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            string? root = RepoPaths.FindRoot();
            string? skip = root == null ? "repository not found next to the test binary" : null;
            return new TestSuiteDescriptor(_Suite, "Settings in the documents", new List<TestCaseDescriptor>
            {
                ServerSuites.Case(_Suite, "Table", _File + " lists every setting with its default and limits", ct => TableAsync(root!, ct), skip),
                ServerSuites.Case(_Suite, "Names", "Every setting and environment variable in the documents exists", ct => NamesAsync(root!, ct), skip),
                ServerSuites.Case(_Suite, "Detects", "A changed table and an unknown name are noticed", ct => DetectsAsync())
            });
        }

        private static async Task TableAsync(string root, CancellationToken token)
        {
            string path = Path.Combine(root, _File);
            string text = (await File.ReadAllTextAsync(path, token).ConfigureAwait(false)).Replace("\r\n", "\n", StringComparison.Ordinal);
            if (Environment.GetEnvironmentVariable("WAFFLE_UPDATE_SETTINGS_DOC") == "1")
            {
                text = SettingsDocument.Write(text, SettingsDocument.Table());
                await File.WriteAllTextAsync(path, text, token).ConfigureAwait(false);
            }
            CoreAssert.True(SettingsDocument.Read(text) == SettingsDocument.Table(), _File + " is out of date. Run this suite with WAFFLE_UPDATE_SETTINGS_DOC=1.");
        }

        private static async Task NamesAsync(string root, CancellationToken token)
        {
            List<string> files = Directory.GetFiles(root, "*.md").Where(f => Path.GetFileName(f) != "CHANGELOG.md" && Path.GetFileName(f) != "V020_PLAN.md")
                .Concat(Directory.GetFiles(Path.Combine(root, "docs"), "*.md", SearchOption.AllDirectories)).Concat(Directory.GetFiles(Path.Combine(root, "docker"), "*.md")).ToList();
            CoreAssert.True(files.Count > 20, "documents found: " + files.Count);
            List<string> problems = new List<string>();
            foreach (string file in files) problems.AddRange(SettingsDocument.Unknown(await File.ReadAllTextAsync(file, token).ConfigureAwait(false)).Select(n => Path.GetFileName(file) + ": " + n));
            CoreAssert.Equal("", String.Join("; ", problems), "names that do not exist");
        }

        private static Task DetectsAsync()
        {
            const string empty = "a\n<!-- settings:begin -->\n<!-- settings:end -->\nb\n";
            string written = SettingsDocument.Write(empty, SettingsDocument.Table());
            CoreAssert.Equal(SettingsDocument.Table(), SettingsDocument.Read(written), "the table comes back");
            CoreAssert.True(SettingsDocument.Read(empty).Length < 1 && SettingsDocument.Table().Contains("| `runs.maxActive` | `4` | 1 to 1,000 | at once |", StringComparison.Ordinal), "a missing table differs");
            CoreAssert.True(written.EndsWith("<!-- settings:end -->\nb\n", StringComparison.Ordinal), "the rest stays");
            CoreAssert.Equal("WAFFLE_RUNS_MAX,runs.maxActiv", String.Join(",", SettingsDocument.Unknown("`runs.maxActive` `runs.maxActiv` `run.name` WAFFLE_RUNS_MAX_ACTIVE WAFFLE_RUNS_MAX WAFFLE_KEY")), "unknown names");
            return Task.CompletedTask;
        }
    }
}
