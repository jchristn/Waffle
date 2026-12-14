namespace Test.Shared.Cli
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Cli.Profiles;
    using Waffle.Subjects;

    /// <summary>
    /// Cli.Profiles: saved subject profiles and settings.
    /// </summary>
    public static class CliProfileTests
    {
        private const string _Suite = "Cli-Profiles";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Cli.Profiles", new List<TestCaseDescriptor>
            {
                Case("SaveStripsSecrets", "Saved profiles never hold a literal key or header values", ct =>
                {
                    string dir = CliHarness.TempDir();
                    ProfileStore store = new ProfileStore(dir);
                    SubjectSpec spec = new SubjectSpec { Model = "m", ApiKey = "sk-secret-xyz", ApiKeyEnv = null, Headers = new List<string> { "X-A: hdr-secret" }, HeaderEnv = new List<string> { "X-B=ENV_B" } };
                    store.Save("local", spec);
                    string text = File.ReadAllText(store.FilePath);
                    CliHarness.Assert(!text.Contains("sk-secret-xyz") && !text.Contains("hdr-secret"), "Secrets were saved.");
                    SubjectSpec? loaded = store.Get("local");
                    CliHarness.Assert(loaded != null && loaded.Model == "m" && loaded.HeaderEnv.Count == 1, "Round trip failed.");
                    CliHarness.Assert(store.List().Count == 1 && store.Delete("local") && store.List().Count == 0, "List or delete failed.");
                    return Task.CompletedTask;
                }),
                Case("InvalidName", "Profile names are validated", ct =>
                {
                    ProfileStore store = new ProfileStore(CliHarness.TempDir());
                    try
                    {
                        store.Save("bad name/..", new SubjectSpec { Model = "m" });
                    }
                    catch (ArgumentException)
                    {
                        return Task.CompletedTask;
                    }
                    throw new InvalidOperationException("Expected ArgumentException.");
                }),
                Case("SettingsRoundTrip", "Settings save and load; a missing file gives defaults", ct =>
                {
                    CliSettingsStore store = new CliSettingsStore(CliHarness.TempDir());
                    CliHarness.Assert(store.Load().DefaultDepth == "standard", "Expected defaults.");
                    store.Save(new CliSettings { ResultsDirectory = "out", DefaultDepth = "quick", Theme = "dark" });
                    CliSettings s = store.Load();
                    CliHarness.Assert(s.ResultsDirectory == "out" && s.DefaultDepth == "quick" && s.Theme == "dark", "Round trip failed.");
                    return Task.CompletedTask;
                }),
                Case("ProfileCommandAndUse", "profile save then check --profile uses the saved subject, overridden by options", async ct =>
                {
                    string config = Path.Combine(CliHarness.TempDir(), "cfg");
                    CliRunResult saved = await CliHarness.RunAsync(new[] { "profile", "save", "ollama", "--model", "qwen", "--endpoint", "http://127.0.0.1:11434/v1", "--api-key-env", "OLLAMA_KEY" },
                        env => env.ConfigDirectory = config, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(saved, 0);
                    CliRunResult listed = await CliHarness.RunAsync(new[] { "profile", "list" }, env => env.ConfigDirectory = config, ct).ConfigureAwait(false);
                    CliHarness.Assert(listed.Stdout.Contains("ollama") && listed.Stdout.Contains("qwen"), "Expected the profile listed.");
                    List<SubjectSpec> seen = new List<SubjectSpec>();
                    CliRunResult check = await CliHarness.RunAsync(new[] { "check", "--profile", "ollama", "--timeout", "30" }, env =>
                    {
                        env.ConfigDirectory = config;
                        env.SubjectFactoryOverride = CliHarness.Echo(null, seen);
                    }, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(check, 0);
                    CliHarness.Assert(seen.Count == 1 && seen[0].Model == "qwen" && seen[0].ApiKeyEnv == "OLLAMA_KEY" && seen[0].Endpoint == "http://127.0.0.1:11434/v1" && seen[0].TimeoutSeconds == 30, "Profile not applied.");
                    CliRunResult missing = await CliHarness.RunAsync(new[] { "check", "--profile", "nope" }, env => env.ConfigDirectory = config, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(missing, 1);
                })
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body)
        {
            return new TestCaseDescriptor(_Suite, id, name, body, new[] { "fast", "cli" }, null);
        }
    }
}
