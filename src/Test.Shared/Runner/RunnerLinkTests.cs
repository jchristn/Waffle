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
    using System.Net.WebSockets;
    using Waffle.Runner;
    using Waffle.Runner.Link;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;

    /// <summary>
    /// RunnerLink on real sockets: handshake, heartbeats, bad input, waits and closing.
    /// </summary>
    public static class RunnerLinkTests
    {
        private const string _Suite = "RunnerLink";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Runner link", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Full", "Messages that wait on a stuck link are limited", FullAsync),
                new TestCaseDescriptor(_Suite, "Heartbeats", "The handshake comes first, then numbered heartbeats with a round trip", HeartbeatsAsync),
                new TestCaseDescriptor(_Suite, "SilentServer", "No answer to the handshake counts as a drop and is tried again", SilentServerAsync),
                new TestCaseDescriptor(_Suite, "Versions", "Another major version is refused, another minor version is not", VersionsAsync),
                new TestCaseDescriptor(_Suite, "RefusalWaits", "Refusals wait longer each time, and an opened link resets the wait", RefusalWaitsAsync),
                new TestCaseDescriptor(_Suite, "DefaultWaits", "The real waits are 3 seconds, and 10 seconds doubling to 5 minutes", DefaultWaitsAsync),
                new TestCaseDescriptor(_Suite, "HttpAnswers", "401 and 403 are refusals; other answers are drops, and redirects are not followed", HttpAnswersAsync),
                new TestCaseDescriptor(_Suite, "CloseStatuses", "The close status decides between a drop and a refusal", CloseStatusesAsync),
                new TestCaseDescriptor(_Suite, "Malformed", "A bad message is answered with an error, and ten of them close the link", MalformedAsync),
                new TestCaseDescriptor(_Suite, "UnknownTypes", "Unknown message types never close the link", UnknownTypesAsync),
                new TestCaseDescriptor(_Suite, "Oversized", "A message above the limit closes the link with status 1009", OversizedAsync),
                new TestCaseDescriptor(_Suite, "HandlerFails", "A failing handler is reported to the server and the link stays", HandlerFailsAsync),
                new TestCaseDescriptor(_Suite, "BusyHeartbeats", "Heartbeats come more often while a run is active, and once more after it", BusyHeartbeatsAsync),
                new TestCaseDescriptor(_Suite, "DeadLink", "A link without heartbeat answers is given up", DeadLinkAsync),
                new TestCaseDescriptor(_Suite, "CleanStop", "Stopping closes with status 1000, at any moment and without delay", CleanStopAsync),
                new TestCaseDescriptor(_Suite, "NotFirst", "Another message before the answer to the handshake is a refusal", NotFirstAsync),
                new TestCaseDescriptor(_Suite, "NoServer", "Without a server the link keeps trying", NoServerAsync),
                new TestCaseDescriptor(_Suite, "Guards", "Bad arguments are refused", GuardsAsync)
            });
        }

        private static Task Send(LinkSession s, string text)
        {
            return s.Server.Link().SendRawAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text);
        }

        private static async Task Connected(LinkSession s)
        {
            await RunnerFixture.UntilAsync(() => s.Handler.States.Contains("Connected"), "connected: " + String.Join(",", s.Log.Lines)).ConfigureAwait(false);
        }

        private static async Task HeartbeatsAsync(CancellationToken ct)
        {
            using (LinkSession s = new LinkSession(new FakeRunnerServer()))
            {
                await RunnerFixture.UntilAsync(() => s.Server.Messages.OfType<RunnerHeartbeat>().Count() >= 4, "four heartbeats").ConfigureAwait(false);
                List<RunnerMessage> got = s.Server.Messages;
                CoreAssert.True(got[0] is RunnerHandshake, "handshake first");
                List<RunnerHeartbeat> beats = got.OfType<RunnerHeartbeat>().Take(4).ToList();
                CoreAssert.Equal("1,2,3,4", String.Join(",", beats.Select(b => b.Sequence)), "numbers");
                CoreAssert.True(beats[0].RoundTripMs == null && beats[3].RoundTripMs is double ms && ms >= 0 && ms < 5000, "round trip");
                CoreAssert.True(s.Link.RoundTripMs != null, "round trip of the link");
                CoreAssert.Equal(0, s.Server.Violations.Count, "violations");
            }
        }

        private static async Task FullAsync(CancellationToken ct)
        {
            using (LinkSession s = new LinkSession(new FakeRunnerServer()))
            {
                await Connected(s).ConfigureAwait(false);
                int taken = 0;
                int done = 0;
                // Nothing is sent while the handler works, as on a link that is stuck.
                s.Handler.OnConnected = () =>
                {
                    for (int i = 0; i < 1500; i++) if (s.Link.Post(new RunnerErrorMessage { Code = "x", Message = "m" })) taken++;
                    Volatile.Write(ref done, 1);
                };
                s.Link.Restart("test");
                await RunnerFixture.UntilAsync(() => Volatile.Read(ref done) == 1, "a new link").ConfigureAwait(false);
                CoreAssert.Equal(1000, taken, "messages that wait");
                await RunnerFixture.UntilAsync(() => s.Server.Messages.OfType<RunnerErrorMessage>().Count() == 1000, "they are sent").ConfigureAwait(false);
                CoreAssert.True(s.Link.Post(new RunnerErrorMessage { Code = "x", Message = "last" }), "there is room again");
            }
        }

        private static async Task SilentServerAsync(CancellationToken ct)
        {
            RunnerTimings t = RunnerFixture.Fast();
            t.HandshakeTimeout = TimeSpan.FromMilliseconds(150);
            using (LinkSession s = new LinkSession(new FakeRunnerServer { AnswerHandshake = false }, t))
            {
                await RunnerFixture.UntilAsync(() => s.Server.Links.Count >= 2, "a second try").ConfigureAwait(false);
                CoreAssert.True(!s.Handler.States.Contains("Connected") && s.Handler.States.Contains("Offline"), "states: " + String.Join(",", s.Handler.States));
                s.Server.AnswerHandshake = true;
                await Connected(s).ConfigureAwait(false);
            }
        }

        private static async Task VersionsAsync(CancellationToken ct)
        {
            string version = "2.0";
            using (LinkSession s = new LinkSession(new FakeRunnerServer { EditAck = (h, a) => a.ProtocolVersion = version }))
            {
                await RunnerFixture.UntilAsync(() => s.Handler.States.Contains("Refused:versionMismatch"), "a refusal").ConfigureAwait(false);
                CoreAssert.True(!s.Handler.States.Contains("Connected"), "not connected");
                CoreAssert.True(s.Log.Lines.Exists(l => l.Contains("2.0", StringComparison.Ordinal) && l.Contains(RunnerProtocol.Version, StringComparison.Ordinal)), "both versions are logged");
                version = "1.9";
                await Connected(s).ConfigureAwait(false);
            }
        }

        private static async Task RefusalWaitsAsync(CancellationToken ct)
        {
            bool accept = false;
            using (LinkSession s = new LinkSession(new FakeRunnerServer
            {
                EditAck = (h, a) =>
                {
                    a.Accepted = accept;
                    if (accept) return;
                    a.Code = RunnerErrorCodes.CredentialInvalid;
                    a.Reason = "unknown runner";
                }
            }))
            {
                await RunnerFixture.UntilAsync(() => s.Server.Attempts.Count >= 6, "six tries").ConfigureAwait(false);
                List<long> at = s.Server.Attempts;
                List<long> waits = at.Skip(1).Zip(at, (b, a) => b - a).ToList();
                // Timers on Windows can end up to 16 ms early.
                long[] least = new long[] { 80, 180, 380, 380, 380 };
                for (int i = 0; i < 5; i++) CoreAssert.True(waits[i] >= least[i], "waits: " + String.Join(",", waits));
                CoreAssert.True(s.Log.Lines.Exists(l => l.Contains("unknown runner", StringComparison.Ordinal)), "the reason is logged");
                accept = true;
                await Connected(s).ConfigureAwait(false);
                int before = s.Server.Attempts.Count;
                await s.Server.Link().CloseAsync(1008, "policy").ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => s.Server.Attempts.Count > before, "again").ConfigureAwait(false);
                CoreAssert.True(s.Log.Lines.Exists(l => l.Contains("status 1008", StringComparison.Ordinal) && l.Contains("in 0.1 seconds", StringComparison.Ordinal)), "the wait starts over: " + String.Join("|", s.Log.Lines.TakeLast(3)));
            }
        }

        private static Task DefaultWaitsAsync(CancellationToken ct)
        {
            RunnerReconnectPolicy p = new RunnerReconnectPolicy(new RunnerTimings());
            CoreAssert.Equal("10 20 40 80 160 300 300 300", String.Join(" ", Enumerable.Range(0, 8).Select(i => p.AfterRefusal().TotalSeconds)), "refusals");
            CoreAssert.Equal(3.0, p.AfterDrop().TotalSeconds, "drop");
            CoreAssert.Equal(10.0, p.AfterRefusal().TotalSeconds, "a drop resets");
            p.AfterRefusal();
            p.Opened();
            CoreAssert.Equal(10.0, p.AfterRefusal().TotalSeconds, "an open link resets");
            for (int i = 0; i < 1000; i++) CoreAssert.True(p.AfterRefusal() <= TimeSpan.FromMinutes(5), "never longer");
            return Task.CompletedTask;
        }

        private static async Task HttpAnswersAsync(CancellationToken ct)
        {
            foreach (KeyValuePair<int, string> c in new Dictionary<int, string> { { 401, "Refused:credentialInvalid" }, { 403, "Refused:credentialInvalid" }, { 404, "Offline" }, { 302, "Offline" }, { 503, "Offline" } })
            {
                using (LinkSession s = new LinkSession(new FakeRunnerServer { RefuseWith = c.Key }))
                {
                    await RunnerFixture.UntilAsync(() => s.Handler.States.Count >= 2, "an outcome for " + c.Key).ConfigureAwait(false);
                    CoreAssert.Equal(c.Value, s.Handler.States[1], "state after " + c.Key);
                    s.Server.RefuseWith = null;
                    await Connected(s).ConfigureAwait(false);
                }
            }
            using (LinkSession s = new LinkSession(new FakeRunnerServer(), null, "another-credential-value"))
                await RunnerFixture.UntilAsync(() => s.Handler.States.Contains("Refused:credentialInvalid"), "a wrong credential").ConfigureAwait(false);
        }

        private static async Task CloseStatusesAsync(CancellationToken ct)
        {
            Dictionary<int, string> expected = new Dictionary<int, string> { { 1000, "Offline" }, { 1001, "Offline" }, { 1011, "Offline" }, { 1002, "Refused:invalidMessage" }, { 1008, "Refused:invalidMessage" }, { 1009, "Refused:invalidMessage" }, { 4001, "Refused:credentialRevoked" }, { 4002, "Refused:handshakeTimeout" }, { 4003, "Refused:credentialInvalid" }, { 4999, "Offline" } };
            foreach (KeyValuePair<int, string> c in expected)
            {
                using (LinkSession s = new LinkSession(new FakeRunnerServer()))
                {
                    await Connected(s).ConfigureAwait(false);
                    await s.Server.Link().CloseAsync(c.Key, "why").ConfigureAwait(false);
                    await RunnerFixture.UntilAsync(() => s.Handler.States.Count(x => x == "Connected") == 2, "connected again").ConfigureAwait(false);
                    CoreAssert.Equal(c.Value, s.Handler.States[2], "state after " + c.Key);
                }
            }
        }

        private static async Task MalformedAsync(CancellationToken ct)
        {
            using (LinkSession s = new LinkSession(new FakeRunnerServer()))
            {
                await Connected(s).ConfigureAwait(false);
                FakeRunnerLink link = s.Server.Link();
                await Send(s, "not json").ConfigureAwait(false);
                await Send(s, "{\"type\":\"runCancel\"}").ConfigureAwait(false);
                await link.SendRawAsync(new byte[] { 1, 2, 3 }, WebSocketMessageType.Binary).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => s.Server.Messages.OfType<RunnerErrorMessage>().Count(e => e.Code == RunnerErrorCodes.InvalidMessage) == 3, "three errors").ConfigureAwait(false);
                await link.SendAsync(new RunnerRunCancel { RunId = "a", LeaseEpoch = 1 }).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => s.Handler.Received.OfType<RunnerRunCancel>().Any(), "a good message still arrives").ConfigureAwait(false);
                for (int i = 0; i < 7; i++) await Send(s, "{").ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => link.ClosedByRunner != null, "the link is closed").ConfigureAwait(false);
                CoreAssert.Equal(WebSocketCloseStatus.ProtocolError, link.ClosedByRunner!.Value, "status");
                CoreAssert.True(s.Handler.States.Contains("Refused:invalidMessage"), "a refusal");
            }
        }

        private static async Task UnknownTypesAsync(CancellationToken ct)
        {
            using (LinkSession s = new LinkSession(new FakeRunnerServer()))
            {
                await Connected(s).ConfigureAwait(false);
                for (int i = 0; i < 40; i++) await Send(s, "{\"type\":\"fromTheFuture\"}").ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => s.Server.Messages.OfType<RunnerErrorMessage>().Count(e => e.Code == RunnerErrorCodes.UnknownType) == 40, "forty errors").ConfigureAwait(false);
                CoreAssert.Equal(1, s.Server.Links.Count, "links");
            }
        }

        private static async Task OversizedAsync(CancellationToken ct)
        {
            using (LinkSession s = new LinkSession(new FakeRunnerServer()))
            {
                await Connected(s).ConfigureAwait(false);
                FakeRunnerLink link = s.Server.Link();
                string fits = "{\"type\":\"runCancel\",\"runId\":\"a\",\"leaseEpoch\":1,\"x\":\"\"}";
                fits = fits.Replace("\"x\":\"", "\"x\":\"" + new string('x', RunnerProtocol.MaxMessageBytes - fits.Length), StringComparison.Ordinal);
                await Send(s, fits).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => s.Handler.Received.OfType<RunnerRunCancel>().Any(), "exactly the limit is accepted").ConfigureAwait(false);
                await Send(s, fits + " ").ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => link.ClosedByRunner != null, "closed").ConfigureAwait(false);
                CoreAssert.Equal(WebSocketCloseStatus.MessageTooBig, link.ClosedByRunner!.Value, "status");
                await RunnerFixture.UntilAsync(() => s.Handler.States.Contains("Refused:messageTooLarge"), "a refusal").ConfigureAwait(false);
            }
        }

        private static async Task HandlerFailsAsync(CancellationToken ct)
        {
            using (LinkSession s = new LinkSession(new FakeRunnerServer()))
            {
                s.Handler.OnMessage = m =>
                {
                    if (m is RunnerRunPause) throw new InvalidOperationException("private detail");
                };
                await Connected(s).ConfigureAwait(false);
                await s.Server.Link().SendAsync(new RunnerRunPause { CorrelationId = "c9", RunId = "a", LeaseEpoch = 1 }).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => s.Server.Messages.OfType<RunnerErrorMessage>().Any(), "an error").ConfigureAwait(false);
                RunnerErrorMessage e = s.Server.Messages.OfType<RunnerErrorMessage>().Single();
                CoreAssert.Equal("c9 internalError", e.CorrelationId + " " + e.Code, "error");
                CoreAssert.True(!(e.Message ?? "").Contains("private", StringComparison.Ordinal), "details stay in the log");
                CoreAssert.Equal(1, s.Server.Links.Count, "links");
            }
        }

        private static async Task BusyHeartbeatsAsync(CancellationToken ct)
        {
            RunnerTimings t = RunnerFixture.Fast();
            t.HeartbeatInterval = TimeSpan.FromMinutes(10);
            t.BusyHeartbeatInterval = TimeSpan.FromMilliseconds(30);
            using (LinkSession s = new LinkSession(new FakeRunnerServer(), t))
            {
                await RunnerFixture.UntilAsync(() => Beats(s).Count == 1, "the first heartbeat").ConfigureAwait(false);
                await Task.Delay(300, ct).ConfigureAwait(false);
                CoreAssert.Equal(1, Beats(s).Count, "heartbeats of an idle runner");
                s.Handler.ActiveRun = "run_1";
                await RunnerFixture.UntilAsync(() => Beats(s).Count >= 5, "heartbeats of a busy runner").ConfigureAwait(false);
                s.Handler.ActiveRun = null;
                await RunnerFixture.UntilAsync(() => Beats(s).Last().ActiveRuns.Count == 0, "a heartbeat without the run").ConfigureAwait(false);
                int count = Beats(s).Count;
                await Task.Delay(300, ct).ConfigureAwait(false);
                CoreAssert.Equal(count, Beats(s).Count, "heartbeats after the run");
            }
            // A longer interval for busy runners never makes heartbeats rarer.
            t = RunnerFixture.Fast();
            t.HeartbeatInterval = TimeSpan.FromMilliseconds(30);
            t.BusyHeartbeatInterval = TimeSpan.FromMinutes(10);
            using (LinkSession s = new LinkSession(new FakeRunnerServer(), t))
            {
                await RunnerFixture.UntilAsync(() => Beats(s).Count >= 4, "heartbeats").ConfigureAwait(false);
            }
        }

        private static List<RunnerHeartbeat> Beats(LinkSession session)
        {
            return session.Server.Messages.OfType<RunnerHeartbeat>().ToList();
        }

        private static async Task DeadLinkAsync(CancellationToken ct)
        {
            RunnerTimings t = RunnerFixture.Fast();
            t.HeartbeatInterval = TimeSpan.FromMilliseconds(50);
            // Long enough that a busy computer does not miss it.
            t.DeadLinkTimeout = TimeSpan.FromMilliseconds(1500);
            using (LinkSession s = new LinkSession(new FakeRunnerServer { AnswerHeartbeats = false }, t))
            {
                await RunnerFixture.UntilAsync(() => s.Server.Links.Count >= 2, "a new link").ConfigureAwait(false);
                CoreAssert.True(s.Log.Lines.Exists(l => l.Contains("stopped answering", StringComparison.Ordinal)), "the reason is logged");
                CoreAssert.True(s.Server.Attempts[1] - s.Server.Attempts[0] >= 1490, "not too early");
                s.Server.AnswerHeartbeats = true;
                await RunnerFixture.UntilAsync(() => s.Link.RoundTripMs != null, "alive again").ConfigureAwait(false);
                int links = s.Server.Links.Count;
                await Task.Delay(2000, ct).ConfigureAwait(false);
                CoreAssert.Equal(links, s.Server.Links.Count, "an answered link stays");
            }
        }

        private static async Task CleanStopAsync(CancellationToken ct)
        {
            using (LinkSession s = new LinkSession(new FakeRunnerServer()))
            {
                await Connected(s).ConfigureAwait(false);
                await s.StopAsync().ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => s.Server.Link().ClosedByRunner != null, "a close").ConfigureAwait(false);
                CoreAssert.Equal(WebSocketCloseStatus.NormalClosure, s.Server.Link().ClosedByRunner!.Value, "status");
                CoreAssert.Equal("Stopped", s.Handler.States.Last(), "last state");
                CoreAssert.True(!s.Link.Post(new RunnerRunRefused { RunId = "a", LeaseEpoch = 1, Code = "x" }), "nothing is taken after a stop");
            }
            // While it waits for the handshake, and while it waits to try again. The real timings are much longer.
            foreach (bool answer in new bool[] { false, true })
            {
                using (LinkSession s = new LinkSession(new FakeRunnerServer { AnswerHandshake = false, RefuseWith = answer ? 401 : null }, new RunnerTimings()))
                {
                    await RunnerFixture.UntilAsync(() => s.Server.Attempts.Count == 1, "a try").ConfigureAwait(false);
                    await Task.Delay(100, ct).ConfigureAwait(false);
                    System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
                    await s.StopAsync().ConfigureAwait(false);
                    CoreAssert.True(sw.ElapsedMilliseconds < 4000, "stopping took " + sw.ElapsedMilliseconds + " ms");
                }
            }
        }

        private static async Task NotFirstAsync(CancellationToken ct)
        {
            FakeRunnerServer server = new FakeRunnerServer { AnswerHandshake = false };
            server.Received = (link, m) => m is RunnerHandshake ? link.SendAsync(new RunnerRunCancel { RunId = "a", LeaseEpoch = 1 }) : Task.CompletedTask;
            using (LinkSession s = new LinkSession(server))
            {
                await RunnerFixture.UntilAsync(() => s.Handler.States.Contains("Refused:handshakeRequired"), "a refusal").ConfigureAwait(false);
                CoreAssert.Equal(0, s.Handler.Received.Count, "the message is not handled");
            }
        }

        private static async Task NoServerAsync(CancellationToken ct)
        {
            FakeRunnerServer server = new FakeRunnerServer();
            server.Stop();
            using (LinkSession s = new LinkSession(server))
            {
                await RunnerFixture.UntilAsync(() => s.Handler.States.Count(x => x == "Offline") >= 3, "three tries").ConfigureAwait(false);
                CoreAssert.True(!s.Link.Post(new RunnerRunRefused { RunId = "a", LeaseEpoch = 1, Code = "x" }), "nothing is taken while offline");
                server.Start();
                await Connected(s).ConfigureAwait(false);
                CoreAssert.Equal(0, s.Link.Reconnects, "the first link is not a reconnect");
            }
        }

        private static Task GuardsAsync(CancellationToken ct)
        {
            RecordingLinkHandler h = new RecordingLinkHandler();
            RunnerTimings t = new RunnerTimings();
            MemoryRunnerLog log = new MemoryRunnerLog();
            CoreAssert.Throws<ArgumentException>(() => new RunnerLink(new Uri("http://a/"), FakeRunnerServer.Credential, t, h, new RunnerSecrets(), log), "http");
            CoreAssert.Throws<ArgumentException>(() => new RunnerLink(new Uri("ws://a/"), "short", t, h, new RunnerSecrets(), log), "credential");
            CoreAssert.Throws<ArgumentNullException>(() => new RunnerLink(new Uri("ws://a/"), FakeRunnerServer.Credential, t, null!, new RunnerSecrets(), log), "handler");
            RunnerLink link = new RunnerLink(new Uri("ws://a/"), FakeRunnerServer.Credential, t, h, new RunnerSecrets(), log);
            CoreAssert.Throws<ArgumentNullException>(() => link.Post(null!), "null message");
            CoreAssert.Throws<ArgumentException>(() => link.Restart(" "), "empty reason");
            link.Restart("nothing to restart");
            link.Wake();
            return Task.CompletedTask;
        }
    }
}
