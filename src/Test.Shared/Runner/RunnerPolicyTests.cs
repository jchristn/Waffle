namespace Test.Shared.Runner
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Packs;
    using Touchstone.Core;
    using Waffle.Exceptions;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Link;
    using Waffle.Runner.Logging;
    using Waffle.Packs;
    using Waffle.Runner.Policy;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;

    /// <summary>
    /// The local policy, its files, keys and secret removal.
    /// </summary>
    public static class RunnerPolicyTests
    {
        private const string _Suite = "RunnerPolicy";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Runner policy and secrets", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Remedies", "A name in a command to paste is quoted, or left out when a shell could read more in it", RemediesAsync),
                new TestCaseDescriptor(_Suite, "Defaults", "API endpoints are allowed and everything else is denied by default", DefaultsAsync),
                new TestCaseDescriptor(_Suite, "File", "The policy file survives a round trip, and damage is reported, not ignored", FileAsync),
                new TestCaseDescriptor(_Suite, "Hosts", "Host patterns match exactly what they say", HostsAsync),
                new TestCaseDescriptor(_Suite, "Endpoints", "Endpoints are checked by host, and link-local addresses never pass", EndpointsAsync),
                new TestCaseDescriptor(_Suite, "Keys", "A key goes only to its hosts and must have a value", KeysAsync),
                new TestCaseDescriptor(_Suite, "Harness", "A harness uses the local program and arguments only", HarnessAsync),
                new TestCaseDescriptor(_Suite, "Command", "A command uses the local definition only", CommandAsync),
                new TestCaseDescriptor(_Suite, "Limits", "Limits are the smaller of both sides", LimitsAsync),
                new TestCaseDescriptor(_Suite, "PackHash", "A pack is identified by the hash of the library, and a changed one is refused", PackHashAsync),
                new TestCaseDescriptor(_Suite, "KeysFile", "keys.env is read only when it is private", KeysFileAsync),
                new TestCaseDescriptor(_Suite, "Secrets", "Secrets are removed from text and JSON in every spelling", SecretsAsync),
                new TestCaseDescriptor(_Suite, "Addresses", "Server addresses need TLS except on loopback", AddressesAsync),
                new TestCaseDescriptor(_Suite, "FileLog", "The log file is private, limited, and one line per message", FileLogAsync),
                new TestCaseDescriptor(_Suite, "MetadataHosts", "The transport never connects to link-local addresses or follows redirects", MetadataHostsAsync)
            });
        }

        private static RunnerPolicyChecker Checker(Action<RunnerPolicy>? edit = null, Dictionary<string, string>? variables = null)
        {
            RunnerPolicy policy = new RunnerPolicy();
            edit?.Invoke(policy);
            return new RunnerPolicyChecker(policy, new RunnerEnvironment(Path.Combine(Path.GetTempPath(), "waffle-none"), n => variables != null && variables.TryGetValue(n, out string? v) ? v : null));
        }

        private static RunnerSubject Api(string? endpoint)
        {
            return new RunnerSubject { Access = RunnerAccessEnum.Api, Provider = "openai", Endpoint = endpoint, Model = "m", Auth = "none" };
        }

        private static string Code(RunnerPolicyChecker checker, RunnerSubject subject)
        {
            return checker.Resolve(subject).Decision.Code ?? "allowed";
        }

        private static Task RemediesAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            foreach (string plain in new string[] { "codex", "my-model_1.0", "a:b" }) CoreAssert.Equal("waffle runner allow harness " + plain, RunnerRemedy.Harness(plain), "plain");
            foreach (string quoted in new string[] { "my model", "llama (8B)", "caf\u00e9", "[::1]:8000" }) CoreAssert.Equal("waffle runner allow command \"" + quoted + "\" --command <file>", RunnerRemedy.Command(quoted), "quoted");
            foreach (string? bad in new string?[] { null, "", " ", "-x", "--all", " x", "a;b", "a&b", "a|b", "$(x)", "`x`", "a\"b", "a'b", "a\\b", "%PATH%", "a!b", "a\nb", "a>b", "a<b", "a^b", "*", "a\u202eb", "\u201cx\u201d" })
            {
                CoreAssert.Equal("waffle runner allow harness <name>", RunnerRemedy.Harness(bad), "harness " + bad);
                CoreAssert.Equal("waffle runner allow command <name> --command <file>", RunnerRemedy.Command(bad), "command " + bad);
                CoreAssert.Equal("waffle runner allow endpoint <host>", RunnerRemedy.Endpoint(bad), "endpoint " + bad);
                CoreAssert.Equal("waffle runner allow key <NAME> --host <host>", RunnerRemedy.Key(bad, bad), "key " + bad);
            }
            CoreAssert.Equal("models.example.com,127.0.0.1:9,,", RunnerRemedy.Host("https://models.example.com/v1") + "," + RunnerRemedy.Host("http://127.0.0.1:9/v1") + "," + RunnerRemedy.Host(null) + "," + RunnerRemedy.Host("x y"), "hosts");
            return Task.CompletedTask;
        }

        private static async Task DefaultsAsync(CancellationToken ct)
        {
            RunnerPolicyChecker c = Checker();
            CoreAssert.Equal("allowed", Code(c, Api("http://10.0.0.5:8080/v1")), "endpoint");
            CoreAssert.Equal("harnessNotAllowed", Code(c, new RunnerSubject { Access = RunnerAccessEnum.Harness, Harness = "claude-code", Model = "m" }), "harness");
            CoreAssert.Equal("commandNotAllowed", Code(c, new RunnerSubject { Access = RunnerAccessEnum.Command, Command = "sh" }), "command");
            CoreAssert.Equal("packNotAllowed", (await c.CheckPackAsync(new RunnerPackRef { Name = "p", Sha256 = new string('0', 64) }, ct).ConfigureAwait(false)).Code, "pack");
            CoreAssert.Equal("api,judge,performance,profiles,resume,suiteChanges,suites", String.Join(",", c.Capabilities(new EvaluatorRunnerExecutor().Capabilities).OrderBy(x => x, StringComparer.Ordinal)), "capabilities");
            CoreAssert.Equal("", String.Join(",", Checker(p => p.Endpoints = new List<string>()).Capabilities(new List<string> { "api", "judge" })), "without endpoints");
            RunnerPolicy d = new RunnerPolicy();
            CoreAssert.Equal("1 4 16 1440 10 Full", d.MaxRuns + " " + d.MaxConcurrency + " " + d.MaxRequests + " " + d.MaxRunMinutes + " " + d.MaxAttempts + " " + d.MaxTelemetryLevel, "limits");
        }

        private static Task FileAsync(CancellationToken ct)
        {
            string folder = RunnerFixture.TempFolder();
            RunnerPolicyStore store = new RunnerPolicyStore(folder);
            CoreAssert.Equal(1, store.Load().MaxRuns, "a missing file means the defaults");
            store.Save(new RunnerPolicy { MaxRuns = 3, Labels = new List<string> { "gpu" }, Harnesses = new List<RunnerHarnessRule> { new RunnerHarnessRule { Name = "codex" } } });
            RunnerPolicy again = store.Load();
            CoreAssert.Equal("3 gpu codex", again.MaxRuns + " " + again.Labels[0] + " " + again.Harnesses[0].Name, "round trip");
            foreach (string bad in new string[] { "", "null", "{", "[]", "{\"maxRuns\":0}", "{\"maxRuns\":\"1\"}", "{\"endpoints\":null}", "{\"endpoints\":[\"http://a\"]}", "{\"harnesses\":[null]}", "{\"harnesses\":[{\"nam\":\"x\"}]}", "{\"schemaVersion\":\"2.0\"}", "{\"extra\":1}" })
            {
                File.WriteAllText(store.FilePath, bad);
                WaffleConfigurationException ex = CoreAssert.Throws<WaffleConfigurationException>(() => store.Load(), "'" + bad + "'");
                CoreAssert.True(ex.Message.Contains("runner.json", StringComparison.Ordinal), "the message names the file");
            }
            Directory.Delete(folder, true);
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RunnerPolicy { MaxRuns = 65 }, "65 runs");
            CoreAssert.Throws<ArgumentNullException>(() => new RunnerPolicy { Commands = null! }, "null list");
            return Task.CompletedTask;
        }

        private static Task HostsAsync(CancellationToken ct)
        {
            string[] yes = new string[] { "*|http://a.b/", "a.b|https://A.B/x", "a.b:8080|http://a.b:8080/", "a.b:443|https://a.b/", "*.b.c|http://a.b.c/", "*.b.c|http://x.a.b.c/", "[::1]|http://[::1]:5/", "[::1]:5|http://[::1]:5/", "a.b|http://a.b:99/" };
            string[] no = new string[] { "a.b|http://a.b.evil.com/", "a.b|http://xa.b/", "a.b:80|https://a.b/", "*.b.c|http://b.c/", "*.b.c|http://xb.c/", "*.b.c|http://b.c.evil/", "a.b|http://evil/a.b" };
            foreach (string s in yes) CoreAssert.True(RunnerHostPattern.Matches(new Uri(s.Split('|')[1]), new string[] { s.Split('|')[0] }), s + " should match");
            foreach (string s in no) CoreAssert.True(!RunnerHostPattern.Matches(new Uri(s.Split('|')[1]), new string[] { s.Split('|')[0] }), s + " should not match");
            foreach (string? s in new string?[] { null, "", "http://a", "a/b", "*a.b", "a.*.b", "a b", "a:", "a:1:2", "a:99999", "*.", "a@b" }) CoreAssert.True(!RunnerHostPattern.IsValid(s), "'" + s + "' is not a pattern");
            return Task.CompletedTask;
        }

        private static Task EndpointsAsync(CancellationToken ct)
        {
            RunnerPolicyChecker one = Checker(p => p.Endpoints = new List<string> { "api.openai.com" });
            CoreAssert.Equal("allowed", Code(one, Api(null)), "the default endpoint of the provider is judged by its real host");
            CoreAssert.Equal("endpointNotAllowed", Code(one, Api("https://api.openai.com.evil.example/v1")), "a similar name");
            foreach (string bad in new string[] { "http://169.254.169.254/latest", "http://[fe80::1]/v1", "http://[fd00:ec2::254]/v1", "http://[::ffff:169.254.169.254]/v1", "http://2852039166/v1", "http://0xA9FEA9FE/v1" })
                CoreAssert.Equal("endpointNotAllowed", Code(Checker(), Api(bad)), bad);
            CoreAssert.Equal("invalidConfiguration", Code(Checker(), Api("http://user:pass@host/v1")), "user information");
            foreach (string bad in new string[] { "file:///etc/passwd", "ftp://a/", "nonsense" }) CoreAssert.Equal("invalidConfiguration", Code(Checker(), Api(bad)), bad);
            return Task.CompletedTask;
        }

        private static Task KeysAsync(CancellationToken ct)
        {
            Dictionary<string, string> vars = new Dictionary<string, string> { { "A_KEY", "value-a" }, { "HOME", "/home/x" } };
            Action<RunnerPolicy> allow = p => p.Keys = new List<RunnerKeyRule> { new RunnerKeyRule { Variable = "A_KEY", Hosts = new List<string> { "good.example" } }, new RunnerKeyRule { Variable = "EMPTY", Hosts = new List<string> { "*" } } };
            RunnerSubject s = Api("https://good.example/v1");
            s.Auth = "bearer";
            s.ApiKeyRef = "env:A_KEY";
            RunnerResolvedSubject ok = Checker(allow, vars).Resolve(s);
            CoreAssert.Equal("A_KEY ", ok.Spec!.ApiKeyEnv + " " + ok.Spec.ApiKey, "a reference stays a reference");
            CoreAssert.Equal("keyNotAllowed", Code(Checker(null, vars), s), "without a rule");
            s.Endpoint = "https://evil.example/v1";
            CoreAssert.Equal("keyNotAllowed", Code(Checker(allow, vars), s), "another host");
            s.ApiKeyRef = "env:HOME";
            CoreAssert.Equal("keyNotAllowed", Code(Checker(allow, vars), s), "any other variable");
            s.ApiKeyRef = "env:EMPTY";
            CoreAssert.Equal("keyMissing", Code(Checker(allow, vars), s), "no value");
            s.ApiKeyRef = null;
            s.Headers.Add(new RunnerHeader { Name = "X-Key", ValueRef = "env:A_KEY" });
            CoreAssert.Equal("keyNotAllowed", Code(Checker(allow, vars), s), "headers obey the same rule");
            return Task.CompletedTask;
        }

        private static Task HarnessAsync(CancellationToken ct)
        {
            Dictionary<string, string> vars = new Dictionary<string, string> { { "LOCAL", "x" } };
            Action<RunnerPolicy> allow = p => p.Harnesses = new List<RunnerHarnessRule> { new RunnerHarnessRule { Name = "codex", ExecutablePath = "/opt/codex", Arguments = new List<string> { "--safe" }, Environment = new List<string> { "K=LOCAL" }, CleanEnvironment = true } };
            RunnerSubject s = new RunnerSubject { Access = RunnerAccessEnum.Harness, Harness = "CODEX", Model = "m" };
            Waffle.Subjects.SubjectSpec spec = Checker(allow, vars).Resolve(s).Spec!;
            CoreAssert.Equal("codex /opt/codex --safe K=LOCAL True", spec.Harness + " " + spec.HarnessPath + " " + String.Join(" ", spec.HarnessArgs) + " " + String.Join(" ", spec.HarnessEnv) + " " + spec.HarnessCleanEnv, "local values");
            CoreAssert.Equal("keyMissing", Code(Checker(allow), s), "a missing variable");
            s.Model = "--dangerously-skip-permissions";
            CoreAssert.Equal("invalidConfiguration", Code(Checker(allow, vars), s), "an option in place of a model");
            return Task.CompletedTask;
        }

        private static Task CommandAsync(CancellationToken ct)
        {
            Action<RunnerPolicy> allow = p => p.Commands = new List<RunnerCommandRule> { new RunnerCommandRule { Name = "model", Executable = "/opt/m", Arguments = new List<string> { "-x" }, Input = "arg", Output = "json", OutputPath = "a.b" } };
            Waffle.Subjects.SubjectSpec spec = Checker(allow).Resolve(new RunnerSubject { Access = RunnerAccessEnum.Command, Command = "model", Model = "other" }).Spec!;
            CoreAssert.Equal("/opt/m -x arg json a.b model", spec.Command + " " + spec.CommandArgs[0] + " " + spec.CommandInput + " " + spec.CommandOutput + " " + spec.CommandOutputPath + " " + spec.Model, "local values");
            foreach (string name in new string[] { "Model", "/opt/m", "model -x" }) CoreAssert.Equal("commandNotAllowed", Code(Checker(allow), new RunnerSubject { Access = RunnerAccessEnum.Command, Command = name }), name);
            CoreAssert.Throws<ArgumentException>(() => new RunnerCommandRule { Input = "shell" }, "input mode");
            return Task.CompletedTask;
        }

        private static Task LimitsAsync(CancellationToken ct)
        {
            RunnerPolicyChecker c = Checker(p =>
            {
                p.MaxConcurrency = 3;
                p.MaxTelemetryLevel = RunnerTelemetryLevelEnum.Standard;
            });
            RunnerRunOffer o = RunnerFixture.Offer("a");
            CoreAssert.Equal("3 Standard", c.Limits(o).Concurrency + " " + c.Limits(o).TelemetryLevel, "the default is limited too");
            o.Settings.Concurrency = 1;
            o.TelemetryLevel = RunnerTelemetryLevelEnum.Summary;
            CoreAssert.Equal("1 Summary", c.Limits(o).Concurrency + " " + c.Limits(o).TelemetryLevel, "the server may ask for less");
            CoreAssert.Equal("unsupported", c.CheckOffer(o, new List<string>()).Code, "a missing capability");
            CoreAssert.True(c.CheckOffer(o, new List<string> { "api" }).Allowed, "with the capability");
            CoreAssert.Throws<ArgumentException>(() => o.Settings.Depth = "bottomless", "an unknown depth");
            return Task.CompletedTask;
        }

        private static async Task PackHashAsync(CancellationToken ct)
        {
            string folder = RunnerFixture.TempFolder();
            PackBuilder builder = new PackBuilder().Task("t", "{'type':'command','commands':[{'executable':'x'}]}");
            RunnerPackRule rule = new RunnerPackRule { Name = "p", Path = folder, Sha256 = builder.Save(folder) };
            TaskPack loaded = await RunnerPackFiles.LoadApprovedAsync(rule, ct).ConfigureAwait(false);
            CoreAssert.Equal((await TaskPackLoader.LoadAsync(folder, ct).ConfigureAwait(false)).ContentHash, "sha256:" + RunnerPackFiles.Sha256(loaded), "the hash of the library");
            RunnerPackRef wanted = new RunnerPackRef { Name = "p", Sha256 = rule.Sha256 };
            RunnerPolicyChecker checker = Checker(p => p.Packs = new List<RunnerPackRule> { rule });
            CoreAssert.True((await checker.CheckPackAsync(wanted, ct).ConfigureAwait(false)).Allowed, "as approved");
            foreach (string change in new string[] { "fixture/value.txt", "fixture/new.txt", TaskPack.ManifestFileName })
            {
                string file = Path.Combine(folder, change);
                string? before = File.Exists(file) ? File.ReadAllText(file) : null;
                File.WriteAllText(file, before == null ? "x" : before + " ");
                CoreAssert.Equal(RunnerErrorCodes.PackChanged, (await checker.CheckPackAsync(wanted, ct).ConfigureAwait(false)).Code, change);
                if (before == null) File.Delete(file);
                else File.WriteAllText(file, before);
            }
            CoreAssert.True((await checker.CheckPackAsync(wanted, ct).ConfigureAwait(false)).Allowed, "changed back");
            Directory.Delete(folder, true);
            CoreAssert.Equal(RunnerErrorCodes.PackChanged, (await checker.CheckPackAsync(wanted, ct).ConfigureAwait(false)).Code, "the folder is gone");
        }

        private static Task KeysFileAsync(CancellationToken ct)
        {
            string folder = RunnerFixture.TempFolder();
            string file = Path.Combine(folder, "keys.env");
            File.WriteAllText(file, "# comment\n\nA = one=1 \nB=\n");
            RunnerEnvironment env = new RunnerEnvironment(folder, n => n == "C" ? "process" : null);
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead);
                CoreAssert.Throws<WaffleConfigurationException>(() => env.Get("A"), "readable by the group");
                CoreAssert.Equal("process", env.Get("C"), "the process environment comes first");
                File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
            CoreAssert.Equal("one=1||", env.Get("A") + "|" + env.Get("B") + "|" + env.Get("NONE"), "values");
            Directory.Delete(folder, true);
            return Task.CompletedTask;
        }

        private static Task SecretsAsync(CancellationToken ct)
        {
            RunnerSecrets s = new RunnerSecrets();
            s.Add("abcd", "abcdefgh", null, "abc", "q\"\\\u00e9\n");
            CoreAssert.Equal("*** *** abc", s.Scrub("abcdefgh abcd abc"), "longest first; very short values are left");
            CoreAssert.Equal("", s.Scrub(null), "null");
            CoreAssert.Equal("{\"a\":\"***\"}", s.ScrubJson("{\"a\":\"\\u0061bcdefgh\"}"), "escaped letters");
            CoreAssert.Equal("[\"x***x\",1.50,null]", s.ScrubJson("[\"xq\\\"\\\\\\u00e9\\nx\",1.50,null]"), "quotes, backslash, accent and line break");
            CoreAssert.True(!s.ScrubJson("{\"abcdefgh\":{\"b\":[\"abcd\"]}}").Contains("abcd", StringComparison.Ordinal), "names and nested values");
            const string clean = "{ \"a\" : \"\\u0041\" }";
            CoreAssert.Equal(clean, s.ScrubJson(clean), "text without secrets is not touched");
            return Task.CompletedTask;
        }

        private static Task AddressesAsync(CancellationToken ct)
        {
            RunnerServerAddress a = new RunnerServerAddress("https://w.example/base", false);
            CoreAssert.Equal("wss://w.example/base/api/v1/runners/connect https://w.example/base/api/v1/runner-enrollments/redeem", a.Link.AbsoluteUri + " " + a.Enrollment.AbsoluteUri, "addresses");
            foreach (string ok in new string[] { "http://localhost:5000", "http://127.0.0.1", "http://[::1]:80/" }) CoreAssert.Equal("ws", new RunnerServerAddress(ok, false).Link.Scheme, ok);
            foreach (string? bad in new string?[] { null, "", "w.example", "ftp://w.example", "http://w.example", "http://localhost.evil.example", "https://u:p@w.example", "https://w.example/?a=1", "https://w.example/#x" })
                CoreAssert.Throws<WaffleConfigurationException>(() => new RunnerServerAddress(bad, false), "'" + bad + "'");
            CoreAssert.Equal("ws://w.example:81/api/v1/runners/connect", new RunnerServerAddress("http://w.example:81", true).Link.AbsoluteUri, "allowed by the user");
            return Task.CompletedTask;
        }

        private static Task FileLogAsync(CancellationToken ct)
        {
            string folder = RunnerFixture.TempFolder();
            string file = Path.Combine(folder, "a.log");
            RunnerFileLog log = new RunnerFileLog(file, RunnerLogLevelEnum.Info, 1024);
            log.Write(RunnerLogLevelEnum.Debug, "hidden");
            log.Write(RunnerLogLevelEnum.Info, "one\r\n2030-01-01T00:00:00.000Z ERROR   forged");
            string[] lines = File.ReadAllLines(file);
            CoreAssert.True(lines.Length == 1 && lines[0].Contains("INFO    one", StringComparison.Ordinal), "one line: " + String.Join("|", lines));
            for (int i = 0; i < 100; i++) log.Write(RunnerLogLevelEnum.Error, "message " + i);
            CoreAssert.Equal(2, Directory.GetFiles(folder).Length, "files");
            CoreAssert.True(new FileInfo(file).Length <= 1024 && new FileInfo(file + ".1").Length <= 1024, "sizes");
            CoreAssert.True(File.ReadAllText(file).Contains("message 99", StringComparison.Ordinal), "the newest line");
            if (!OperatingSystem.IsWindows()) CoreAssert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(file), "mode");
            RunnerSecrets secrets = new RunnerSecrets();
            secrets.Add("very-secret");
            new RunnerScrubbedLog(log, secrets).Write(RunnerLogLevelEnum.Info, "key very-secret");
            CoreAssert.True(!File.ReadAllText(file).Contains("very-secret", StringComparison.Ordinal), "scrubbed");
            Directory.Delete(folder, true);
            log.Write(RunnerLogLevelEnum.Info, "the folder is gone, and nothing throws");
            return Task.CompletedTask;
        }

        private static async Task MetadataHostsAsync(CancellationToken ct)
        {
            using (RunnerHttpTransport transport = new RunnerHttpTransport())
            using (System.Net.Http.HttpClient client = new System.Net.Http.HttpClient(transport.GetHandler(new Uri("http://a/")), false))
            using (FakeRunnerServer server = new FakeRunnerServer { RefuseWith = 302 })
            {
                string message = "";
                try { await client.GetAsync("http://169.254.169.254/", ct).ConfigureAwait(false); }
                catch (System.Net.Http.HttpRequestException ex) { message = ex.ToString(); }
                CoreAssert.True(message.Contains("never contacts", StringComparison.Ordinal), "blocked: " + message);
                using (System.Net.Http.HttpResponseMessage r = await client.GetAsync(server.Url, ct).ConfigureAwait(false)) CoreAssert.Equal(302, (int)r.StatusCode, "a redirect is not followed");
            }
        }
    }
}
