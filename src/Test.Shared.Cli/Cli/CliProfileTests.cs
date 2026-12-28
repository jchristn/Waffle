namespace Test.Shared.Cli
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Performance;
    using Test.Shared.Stub;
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
                Case("OllamaProvider", "ollama is accepted for the subject and the judge, needs no address with a path, and is reported and saved as Ollama", async ct =>
                {
                    List<string> asked = new List<string>();
                    using (PacedModelServer server = new PacedModelServer(r =>
                    {
                        lock (asked) asked.Add(r.Path);
                        return r.Path == "/v1/chat/completions" ? PacedReply.Complete("openai", 0) : r.Path == "/api/show" ? PacedReply.Json(200, "{\"parameters\":\"num_ctx 65536\"}") : PacedReply.Json(404, "{}");
                    }))
                    {
                        string dir = CliHarness.TempDir();
                        string report = Path.Combine(dir, "report.json");
                        CliRunResult run = await CliHarness.RunAsync(new[] { "run", "--provider", "ollama", "--endpoint", server.BaseUrl, "--model", "m", "--dimensions", "output", "--depth", "quick", "--seed", "3", "--no-journal",
                            "--judge-provider", "ollama", "--judge-model", "j", "--judge-endpoint", server.BaseUrl, "--output", report }, null, ct).ConfigureAwait(false);
                        CliHarness.Assert(File.Exists(report), "No report: " + run.Stderr);
                        string text = File.ReadAllText(report);
                        CliHarness.Assert(text.Contains("\"provider\": \"ollama\"", StringComparison.Ordinal) && !text.Contains("\"provider\": \"openai\"", StringComparison.Ordinal) && text.Contains(server.BaseUrl + "/v1", StringComparison.Ordinal), "The report must name Ollama and the full address.");
                        CliHarness.Assert(run.Stderr.Contains("Context limit: 65536 tokens", StringComparison.Ordinal), "The local server must be asked for its context: " + run.Stderr);
                        lock (asked) CliHarness.Assert(asked.TrueForAll(a => a == "/v1/chat/completions" || a == "/v1/models" || a == "/api/show" || a == "/api/ps" || a == "/api/generate"), "Paths: " + String.Join(" ", asked));
                    }

                    // Without an address, the default one is on this computer, so a real run would ask it.
                    CliRunResult plan = await CliHarness.RunAsync(new[] { "run", "--provider", "ollama", "--model", "m", "--dimensions", "output", "--dry-run" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(plan, 0);
                    CliHarness.Assert(plan.Stdout.Contains("a real run asks the local model server", StringComparison.Ordinal), "The default address of Ollama is a loopback address: " + plan.Stdout);
                    CliRunResult wrong = await CliHarness.RunAsync(new[] { "run", "--provider", "olama", "--model", "m", "--dry-run" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(wrong, 2);
                    CliHarness.Assert(wrong.Stderr.Contains("ollama", StringComparison.Ordinal), "The message must list ollama: " + wrong.Stderr);

                    ProfileStore store = new ProfileStore(CliHarness.TempDir());
                    store.Save("local", new SubjectSpec { Provider = "ollama", Model = "m" });
                    CliHarness.Assert(store.Get("local")!.Provider == "ollama", "A saved subject keeps the provider.");
                }),
                Case("SmallWindow", "A dry run and a run say how many cases do not fit the context window of the server, and which window it is", async ct =>
                {
                    using (StubOllama server = new StubOllama(8192, true, new Dictionary<string, string>()))
                    {
                        string[] args = new[] { "run", "--provider", "ollama", "--endpoint", server.Server.BaseUrl, "--model", StubOllama.Model, "--dimensions", "context.needle.depth", "--variants", "6", "--trials", "1", "--seed", "3", "--no-journal" };
                        CliRunResult plan = await CliHarness.RunAsync(args.Append("--dry-run").ToArray(), null, ct).ConfigureAwait(false);
                        CliHarness.ExpectExit(plan, 0);
                        CliHarness.Assert(plan.Stdout.Contains("Context window:    8192 tokens (/api/ps context_length)", StringComparison.Ordinal) && plan.Stdout.Contains("does not fit the context window of 8192 tokens", StringComparison.Ordinal), plan.Stdout);
                        CliHarness.Assert(plan.Stdout.Contains("Context limit:     32768 tokens", StringComparison.Ordinal) && server.Server.Requests.All(q => q.Provider == "models"), "A small window does not change the limit, and nothing is sent.");
                        CliRunResult run = await CliHarness.RunAsync(args, null, ct).ConfigureAwait(false);
                        CliHarness.Assert(run.Stderr.Contains("8192 tokens", StringComparison.Ordinal) && server.Cut == 0, "The run warns and cuts nothing: " + run.Stderr);
                    }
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
