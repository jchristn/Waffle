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
    using Touchstone.Core;
    using System.Text.Json.Nodes;
    using Waffle.Exceptions;
    using Waffle.Runner.Enrollment;
    using Waffle.Runner.Link;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Enrollment and the credential file.
    /// </summary>
    public static class RunnerEnrollmentTests
    {
        private const string _Suite = "RunnerEnrollment";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Runner enrollment", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Success", "The token is exchanged for a credential that connects", SuccessAsync),
                new TestCaseDescriptor(_Suite, "Refusals", "Refusals carry the code of the server and never the token", RefusalsAsync),
                new TestCaseDescriptor(_Suite, "BadAnswers", "An answer that is not valid is refused without repeating it", BadAnswersAsync),
                new TestCaseDescriptor(_Suite, "Unreachable", "A server that is away gives a clear error", UnreachableAsync),
                new TestCaseDescriptor(_Suite, "CredentialFile", "The credential file is private, checked and never quoted", CredentialFileAsync)
            });
        }

        private const string _Token = "one-time-token-12345";

        private static Task<RunnerCredential> Enroll(FakeRunnerServer server, CancellationToken ct)
        {
            return new RunnerEnroller().EnrollAsync(new RunnerServerAddress(server.Url, false), false, _Token, "office", new List<string> { "gpu" }, ct);
        }

        private static async Task<WaffleException> Fails(FakeRunnerServer server, string what, CancellationToken ct)
        {
            try
            {
                await Enroll(server, ct).ConfigureAwait(false);
            }
            catch (WaffleException ex)
            {
                CoreAssert.True(!ex.ToString().Contains(_Token, StringComparison.Ordinal), "the token is in the error");
                return ex;
            }
            throw new InvalidOperationException("Enrolled: " + what);
        }

        private static async Task SuccessAsync(CancellationToken ct)
        {
            string body = "";
            using (FakeRunnerServer server = new FakeRunnerServer())
            {
                server.Enroll = b =>
                {
                    body = b;
                    return new KeyValuePair<int, string>(201, "{\"runnerId\":\"rnr_9\",\"name\":\"renamed\",\"credential\":\"" + FakeRunnerServer.Credential + "\"}");
                };
                RunnerCredential c = await Enroll(server, ct).ConfigureAwait(false);
                CoreAssert.Equal("rnr_9 renamed " + server.Url + " False " + FakeRunnerServer.Credential, c.RunnerId + " " + c.Name + " " + c.Server + " " + c.AllowInsecure + " " + c.Secret, "credential");
                JsonNode sent = JsonNode.Parse(body)!;
                CoreAssert.Equal(_Token + " office 1.0 gpu", sent["token"] + " " + sent["name"] + " " + sent["protocolVersion"] + " " + sent["labels"]![0], "request");
                CoreAssert.True(sent["platform"]!.ToString().Length > 0 && sent["architecture"]!.ToString().Length > 0 && sent["waffleVersion"]!.ToString().Length > 0, "facts about the computer");
            }
        }

        private static async Task RefusalsAsync(CancellationToken ct)
        {
            using (FakeRunnerServer server = new FakeRunnerServer())
            {
                server.Enroll = b => new KeyValuePair<int, string>(409, "{\"code\":\"tokenInvalid\",\"message\":\"used before\"}");
                RunnerProtocolException ex = (RunnerProtocolException)await Fails(server, "used token", ct).ConfigureAwait(false);
                CoreAssert.True(ex.Code == RunnerErrorCodes.TokenInvalid && ex.Message.Contains("used before", StringComparison.Ordinal), "code and message: " + ex.Message);
                foreach (KeyValuePair<int, string> c in new Dictionary<int, string> { { 401, RunnerErrorCodes.TokenInvalid }, { 404, RunnerErrorCodes.TokenInvalid }, { 500, RunnerErrorCodes.InternalError }, { 302, RunnerErrorCodes.InternalError } })
                {
                    server.Enroll = b => new KeyValuePair<int, string>(c.Key, "<html>");
                    CoreAssert.Equal(c.Value, ((RunnerProtocolException)await Fails(server, "status " + c.Key, ct).ConfigureAwait(false)).Code, "status " + c.Key);
                }
            }
        }

        private static async Task BadAnswersAsync(CancellationToken ct)
        {
            using (FakeRunnerServer server = new FakeRunnerServer())
            {
                foreach (string body in new string[] { "", "null", "[]", "{}", "<html>", "{\"runnerId\":\"a\",\"credential\":\"short-secret\"}", "{\"runnerId\":\"../a\",\"credential\":\"" + FakeRunnerServer.Credential + "\"}", "{\"credential\":\"" + FakeRunnerServer.Credential + "\"}", new string(' ', 100000) })
                {
                    server.Enroll = b => new KeyValuePair<int, string>(200, body);
                    WaffleException ex = await Fails(server, body.Trim(), ct).ConfigureAwait(false);
                    CoreAssert.True(!ex.ToString().Contains("short-secret", StringComparison.Ordinal) && !ex.ToString().Contains(FakeRunnerServer.Credential, StringComparison.Ordinal), "the answer is quoted: " + ex.Message);
                }
            }
        }

        private static async Task UnreachableAsync(CancellationToken ct)
        {
            FakeRunnerServer server = new FakeRunnerServer();
            server.Stop();
            WaffleException ex = await Fails(server, "no server", ct).ConfigureAwait(false);
            CoreAssert.True(ex.Message.Contains("Could not reach http://127.0.0.1:", StringComparison.Ordinal), ex.Message);
        }

        private static Task CredentialFileAsync(CancellationToken ct)
        {
            string folder = Path.Combine(RunnerFixture.TempFolder(), "runner");
            RunnerCredentialStore store = new RunnerCredentialStore(folder);
            CoreAssert.True(store.Load() == null, "missing");
            store.Prepare();
            CoreAssert.Equal(0, Directory.GetFiles(folder).Length, "the check leaves nothing behind");
            store.Save(new RunnerCredential { Server = "https://w/", RunnerId = "r", Name = "n", Secret = FakeRunnerServer.Credential });
            CoreAssert.Equal(FakeRunnerServer.Credential, store.Load()!.Secret, "round trip");
            if (!OperatingSystem.IsWindows())
            {
                CoreAssert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(store.FilePath), "file mode");
                CoreAssert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(folder), "folder mode");
                File.SetUnixFileMode(store.FilePath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.OtherRead);
                CoreAssert.True(CoreAssert.Throws<WaffleConfigurationException>(() => store.Load(), "readable by others").Message.Contains("chmod 600", StringComparison.Ordinal), "remedy");
                File.SetUnixFileMode(store.FilePath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
            foreach (string bad in new string[] { "{", "{}", "null", "{\"secret\":\"" + FakeRunnerServer.Credential + "\" x}", "{\"secret\":\"tiny-secret\"}" })
            {
                File.WriteAllText(store.FilePath, bad);
                WaffleConfigurationException ex = CoreAssert.Throws<WaffleConfigurationException>(() => store.Load(), "'" + bad + "'");
                CoreAssert.True(!ex.ToString().Contains("secret\":", StringComparison.Ordinal) && !ex.ToString().Contains("tiny-secret", StringComparison.Ordinal), "the file is quoted");
            }
            Directory.Delete(Path.GetDirectoryName(folder)!, true);
            return Task.CompletedTask;
        }
    }
}
