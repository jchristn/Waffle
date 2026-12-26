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
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// <c>docs/SERVER.md</c> lists every setting, no document names one that does not exist, and the dashboard has the
    /// English texts that its languages are translated from. With <c>WAFFLE_UPDATE_SETTINGS_DOC=1</c> the suite writes them.
    /// </summary>
    public static class SettingsDocumentTests
    {
        private const string _Suite = "ServerSettingsDocument";
        private const string _File = "docs/SERVER.md";
        private const string _English = "dashboard/src/i18n/locales/en.json";
        private const string _Mock = "dashboard/mock/settings.json";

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
                ServerSuites.Case(_Suite, "English", _English + " has the name and description of every setting, word for word", ct => WrittenAsync(root!, _English, SettingsTexts.English, "Then translate them: docs/I18N.md.", ct), skip),
                ServerSuites.Case(_Suite, "Mock", _Mock + " has every setting as the server describes it", ct => WrittenAsync(root!, _Mock, SettingsTexts.Mock, "", ct), skip),
                ServerSuites.Case(_Suite, "TextsDetect", "A changed, missing or removed text of a setting is noticed, and other texts stay", ct => TextsDetectAsync()),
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

        private static async Task WrittenAsync(string root, string file, Func<string, string> write, string next, CancellationToken token)
        {
            string path = Path.Combine(root, file);
            string text = (await File.ReadAllTextAsync(path, token).ConfigureAwait(false)).Replace("\r\n", "\n", StringComparison.Ordinal);
            string wanted = write(text);
            if (Environment.GetEnvironmentVariable("WAFFLE_UPDATE_SETTINGS_DOC") == "1") await File.WriteAllTextAsync(path, wanted, token).ConfigureAwait(false);
            else CoreAssert.True(text == wanted, (file + " is out of date. Run this suite with WAFFLE_UPDATE_SETTINGS_DOC=1. " + next).Trim());
        }

        private static Task TextsDetectAsync()
        {
            string english = SettingsTexts.English("{\"common.save\":\"Save & \u00e9\",\"zoo\":\"z\"}");
            CoreAssert.True(english.Contains("\"common.save\": \"Save & \u00e9\"", StringComparison.Ordinal) && english.Contains("\"zoo\": \"z\"", StringComparison.Ordinal), "other texts stay");
            foreach (SettingDefinition setting in SettingsCatalog.All) CoreAssert.True(english.Contains("\"serverSetting." + setting.Name + "\": \"" + setting.Title + "\"", StringComparison.Ordinal) && english.Contains("\"serverSettingHelp." + setting.Name + "\": \"" + setting.Description + "\"", StringComparison.Ordinal), setting.Name);
            CoreAssert.Equal(english, SettingsTexts.English(english), "nothing changes twice");
            foreach (string stale in new string[] { english.Replace("Largest upload", "Biggest upload", StringComparison.Ordinal), english.Replace("  \"serverSetting.rest.port\": \"Port\",\n", "", StringComparison.Ordinal), english.Replace("\"zoo\"", "\"serverSetting.rest.gone\": \"x\",\n  \"zoo\"", StringComparison.Ordinal) })
            {
                CoreAssert.True(stale != english, "the text was changed");
                CoreAssert.Equal(english, SettingsTexts.English(stale), "the catalog comes back");
            }
            string mock = SettingsTexts.Mock("[]");
            string pretended = mock.Replace("\"value\":\"8840\"", "\"value\":\"9000\"", StringComparison.Ordinal);
            CoreAssert.True(pretended != mock && SettingsTexts.Mock(pretended) == pretended, "the value of the mock server stays");
            CoreAssert.Equal(mock, SettingsTexts.Mock(mock.Replace("Largest upload", "Biggest upload", StringComparison.Ordinal)), "a changed text of the mock server is noticed");
            return Task.CompletedTask;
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
            CoreAssert.True(SettingsDocument.Read(empty).Length < 1 && SettingsDocument.Table().Contains("| `runs.maxActive` | Runs at once | `4` | 1 to 1,000 | at once |", StringComparison.Ordinal), "a missing table differs");
            CoreAssert.True(SettingsDocument.Table().Contains("| `4194304` | 1,024 to 1,073,741,824 bytes |", StringComparison.Ordinal), "limits have their unit");
            CoreAssert.True(written.EndsWith("<!-- settings:end -->\nb\n", StringComparison.Ordinal), "the rest stays");
            CoreAssert.Equal("WAFFLE_RUNS_MAX,runs.maxActiv", String.Join(",", SettingsDocument.Unknown("`runs.maxActive` `runs.maxActiv` `run.name` WAFFLE_RUNS_MAX_ACTIVE WAFFLE_RUNS_MAX WAFFLE_KEY")), "unknown names");
            return Task.CompletedTask;
        }
    }
}
