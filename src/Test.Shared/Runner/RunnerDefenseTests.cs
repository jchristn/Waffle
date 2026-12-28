namespace Test.Shared.Runner
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Net.Sockets;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Exceptions;
    using Waffle.Hosting;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Policy;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;
    using Waffle.Runner.Spool;
    using Waffle.Telemetry;

    /// <summary>
    /// A server that means harm: addresses, headers, sizes and rates. Also records that are written once, and the sink that
    /// forwards telemetry.
    /// </summary>
    public static class RunnerDefenseTests
    {
        private const string _Suite = "RunnerDefense";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Runner against a hostile server", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Addresses", "Metadata addresses are blocked in every form that reaches them", AddressesAsync),
                new TestCaseDescriptor(_Suite, "Names", "A name that resolves to a blocked address is not contacted", NamesAsync),
                new TestCaseDescriptor(_Suite, "Timing", "New connections are measured, and connections that were open are not", TimingAsync),
                new TestCaseDescriptor(_Suite, "SignsOfLife", "Sockets for models ask the other side for signs of life", SignsOfLifeAsync),
                new TestCaseDescriptor(_Suite, "Redirects", "A redirect is not followed, so a key stays with its host", RedirectsAsync),
                new TestCaseDescriptor(_Suite, "ResponseSize", "An endless reply ends at the limit, also when it is compressed", ResponseSizeAsync),
                new TestCaseDescriptor(_Suite, "Headers", "Headers of the connection cannot be set", HeadersAsync),
                new TestCaseDescriptor(_Suite, "PlainKeys", "A key crosses the network unencrypted only when the owner named the port", PlainKeysAsync),
                new TestCaseDescriptor(_Suite, "RefusedSecrets", "A refused offer cannot make the runner mask words", RefusedSecretsAsync),
                new TestCaseDescriptor(_Suite, "ShortSecrets", "Secrets equal to words of the protocol leave its messages readable", ShortSecretsAsync),
                new TestCaseDescriptor(_Suite, "HeldRuns", "Runs that the server never acknowledges are limited", HeldRunsAsync),
                new TestCaseDescriptor(_Suite, "Limiter", "The gated limiter takes one place, none while paused, and names the run", LimiterAsync),
                new TestCaseDescriptor(_Suite, "Keys", "The spool knows the keys of messages that were written, and only those", KeysAsync),
                new TestCaseDescriptor(_Suite, "WriteOnce", "A keyed record is written once, also after a restart, and again when it was lost", WriteOnceAsync),
                new TestCaseDescriptor(_Suite, "Sink", "Telemetry reaches the server once, with and without content", SinkAsync)
            });
        }

        private static Task SignsOfLifeAsync(CancellationToken token)
        {
            using (Socket socket = ModelSocket.Create())
            {
                CoreAssert.True(socket.NoDelay, "small messages are sent at once");
                CoreAssert.True((int)socket.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive)! != 0, "signs of life are on");
                CoreAssert.Equal(ModelSocket.IdleSeconds, (int)socket.GetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveTime)!, "silence before the first question");
                CoreAssert.Equal(ModelSocket.IntervalSeconds, (int)socket.GetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveInterval)!, "time between questions");
                CoreAssert.Equal(ModelSocket.Probes, (int)socket.GetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveRetryCount)!, "questions before the end");
            }
            return Task.CompletedTask;
        }

        private static async Task InFolderAsync(Func<string, Task> test)
        {
            string folder = RunnerFixture.TempFolder();
            try
            {
                await test(folder).ConfigureAwait(false);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        private static Task AddressesAsync(CancellationToken ct)
        {
            foreach (string bad in new string[] { "169.254.169.254", "169.254.0.1", "100.100.100.200", "168.63.129.16", "192.0.0.192", "fe80::1", "fe80::1%1", "fd00:ec2::254", "fd20:ce::254", "::ffff:169.254.169.254", "::169.254.169.254", "::ffff:0:169.254.169.254", "64:ff9b::169.254.169.254", "64:ff9b:1::169.254.169.254", "2002:a9fe:a9fe::1", "::ffff:100.100.100.200" })
                CoreAssert.True(RunnerHttpTransport.IsBlocked(IPAddress.Parse(bad)), bad + " is not blocked");
            foreach (string good in new string[] { "127.0.0.1", "::1", "10.0.0.5", "192.168.1.20", "100.64.0.1", "8.8.8.8", "169.253.1.1", "2606:4700::1111", "fd12:3456::1", "64:ff9b::8.8.8.8", "2002:808:808::1", "::ffff:10.0.0.5" })
                CoreAssert.True(!RunnerHttpTransport.IsBlocked(IPAddress.Parse(good)), good + " is blocked");
            CoreAssert.Throws<ArgumentNullException>(() => RunnerHttpTransport.IsBlocked(null!), "null");
            return Task.CompletedTask;
        }

        private static async Task NamesAsync(CancellationToken ct)
        {
            // The handler resolves these itself, so the check covers what the name leads to and not how it is written.
            using (RunnerHttpTransport transport = new RunnerHttpTransport())
            using (HttpClient client = new HttpClient(transport.GetHandler(new Uri("http://x/")), false) { Timeout = TimeSpan.FromSeconds(10) })
            {
                foreach (string address in new string[] { "http://169.254.169.254/latest", "http://2852039166/", "http://[::ffff:a9fe:a9fe]/", "http://100.100.100.200/" })
                {
                    HttpRequestException refused = await Packs.PackAssert.ThrowsAsync<HttpRequestException>(() => client.GetAsync(new Uri(address), ct), address).ConfigureAwait(false);
                    CoreAssert.True(refused.ToString().Contains("never contacts", StringComparison.Ordinal), address + ": " + refused.Message);
                }
            }
        }

        private static async Task<ConnectionTiming> TimedAsync(HttpClient client, Uri uri, CancellationToken ct)
        {
            ConnectionTiming timing = new ConnectionTiming();
            using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, uri))
            {
                request.Options.Set(ConnectionTiming.Key, timing);
                using (HttpResponseMessage response = await client.SendAsync(request, ct).ConfigureAwait(false)) await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            }
            return timing;
        }

        private static Task TimingAsync(CancellationToken ct)
        {
            return WithServerAsync(async (request, stream) =>
            {
                // Two requests on one connection.
                byte[] reply = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 1\r\n\r\nx");
                await stream.WriteAsync(reply, ct).ConfigureAwait(false);
                if (await stream.ReadAsync(new byte[65536], ct).ConfigureAwait(false) > 0) await stream.WriteAsync(reply, ct).ConfigureAwait(false);
            }, async (uri, client) =>
            {
                ConnectionTiming first = await TimedAsync(client, uri, ct).ConfigureAwait(false);
                CoreAssert.True(first.Opened && first.DnsMs >= 0 && first.ConnectMs > 0 && first.TlsMs == null, "first: " + first.Opened + " " + first.DnsMs + " " + first.ConnectMs + " " + first.TlsMs);
                ConnectionTiming second = await TimedAsync(client, uri, ct).ConfigureAwait(false);
                CoreAssert.True(!second.Opened && second.ConnectMs == null, "the second request uses the open connection");
            });
        }

        // Answers every connection with fixed bytes.
        private static async Task ServeAsync(TcpListener listener, Func<string, NetworkStream, Task> answer, CancellationToken stop)
        {
            try
            {
                while (true)
                {
                    using (TcpClient client = await listener.AcceptTcpClientAsync(stop).ConfigureAwait(false))
                    {
                        NetworkStream stream = client.GetStream();
                        byte[] buffer = new byte[65536];
                        int read = await stream.ReadAsync(buffer, stop).ConfigureAwait(false);
                        try
                        {
                            await answer(Encoding.ASCII.GetString(buffer, 0, read), stream).ConfigureAwait(false);
                        }
                        catch (IOException)
                        {
                            // The runner hung up, as it should.
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // The test ended.
            }
            catch (SocketException) when (stop.IsCancellationRequested)
            {
                // Windows can end a waiting accept with an aborted operation instead.
            }
        }

        private static async Task WithServerAsync(Func<string, NetworkStream, Task> answer, Func<Uri, HttpClient, Task> test)
        {
            TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            using (CancellationTokenSource stop = new CancellationTokenSource())
            using (RunnerHttpTransport transport = new RunnerHttpTransport())
            {
                Task serving = ServeAsync(listener, answer, stop.Token);
                Uri uri = new Uri("http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port + "/");
                using (HttpClient client = new HttpClient(transport.GetHandler(uri), false)) await test(uri, client).ConfigureAwait(false);
                stop.Cancel();
                await serving.ConfigureAwait(false);
            }
            listener.Stop();
        }

        private static Task RedirectsAsync(CancellationToken ct)
        {
            int requests = 0;
            return WithServerAsync(async (request, stream) =>
            {
                requests++;
                await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 302 Found\r\nLocation: /again\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"), ct).ConfigureAwait(false);
            }, async (uri, client) =>
            {
                using (HttpResponseMessage response = await client.GetAsync(uri, ct).ConfigureAwait(false)) CoreAssert.Equal("302 1", (int)response.StatusCode + " " + requests, "status and requests");
            });
        }

        private static Task ResponseSizeAsync(CancellationToken ct)
        {
            byte[] zeros = new byte[1048576];
            return WithServerAsync(async (request, stream) =>
            {
                bool packed = request.Contains("/packed", StringComparison.Ordinal);
                await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\n" + (packed ? "Content-Encoding: gzip\r\n" : "") + "Connection: close\r\n\r\n"), ct).ConfigureAwait(false);
                if (!packed)
                {
                    for (int i = 0; i < 200; i++) await stream.WriteAsync(zeros, ct).ConfigureAwait(false);
                    return;
                }
                using (GZipStream gzip = new GZipStream(stream, CompressionLevel.Fastest, true)) for (int i = 0; i < 200; i++) await gzip.WriteAsync(zeros, ct).ConfigureAwait(false);
            }, async (uri, client) =>
            {
                foreach (string path in new string[] { "plain", "packed" })
                {
                    using (HttpResponseMessage response = await client.GetAsync(new Uri(uri, path), HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
                    using (Stream body = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
                    {
                        CoreAssert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType, "headers are kept");
                        long total = 0;
                        byte[] buffer = new byte[1048576];
                        SubjectException ended = await Packs.PackAssert.ThrowsAsync<SubjectException>(async () =>
                        {
                            int read;
                            while ((read = await body.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0) total += read;
                        }, path).ConfigureAwait(false);
                        CoreAssert.True(ended.Message.Contains("64 MB", StringComparison.Ordinal) && !ended.IsTransient && total <= RunnerHttpTransport.MaxResponseBytes, path + ": " + total + " " + ended.Message);
                    }
                }
            });
        }

        private static RunnerPolicyChecker Checker(Action<RunnerPolicy>? edit = null)
        {
            RunnerPolicy policy = new RunnerPolicy();
            edit?.Invoke(policy);
            return new RunnerPolicyChecker(policy, new RunnerEnvironment(Path.Combine(Path.GetTempPath(), "waffle-none"), n => n == "A_KEY" ? "value-of-a" : null));
        }

        private static Task HeadersAsync(CancellationToken ct)
        {
            foreach (string name in new string[] { "Host", "host", "Content-Length", "Transfer-Encoding", "Connection", "Proxy-Authorization", "Upgrade", "Expect", "TE" })
            {
                RunnerSubject s = RunnerFixture.Offer("x").Subject;
                s.Headers.Add(new RunnerHeader { Name = name, Value = "inner.example" });
                CoreAssert.Equal(RunnerErrorCodes.InvalidConfiguration, Checker().Resolve(s).Decision.Code, name);
                s = RunnerFixture.Offer("x").Subject;
                s.Auth = "header";
                s.AuthHeader = name;
                s.ApiKey = "some-key-value";
                CoreAssert.Equal(RunnerErrorCodes.InvalidConfiguration, Checker().Resolve(s).Decision.Code, name + " for the key");
            }
            RunnerSubject fine = RunnerFixture.Offer("x").Subject;
            fine.Headers.Add(new RunnerHeader { Name = "X-Tenant", Value = "a" });
            CoreAssert.True(Checker().Resolve(fine).Decision.Allowed, "an ordinary header");
            CoreAssert.Throws<ArgumentException>(() => new RunnerSubject { AuthHeader = "X Y" }, "not a header name");
            CoreAssert.Throws<ArgumentException>(() => new RunnerPackRef { Name = "a\u001b[2J" }, "control characters in a pack name");
            return Task.CompletedTask;
        }

        private static Task PlainKeysAsync(CancellationToken ct)
        {
            Dictionary<string, string> cases = new Dictionary<string, string>
            {
                { "http://gpu.example:8000/v1", RunnerErrorCodes.KeyNotAllowed }, { "https://gpu.example/v1", "allowed" }, { "https://gpu.example:8443/v1", "allowed" }, { "http://box.example:8000/v1", "allowed" },
                { "http://box.example:8001/v1", RunnerErrorCodes.KeyNotAllowed }, { "http://127.0.0.1:9/v1", "allowed" }
            };
            foreach (KeyValuePair<string, string> c in cases)
            {
                RunnerSubject s = RunnerFixture.Offer("x").Subject;
                s.Endpoint = c.Key;
                s.Auth = "bearer";
                s.ApiKeyRef = "env:A_KEY";
                RunnerDecision decision = Checker(p => p.Keys = new List<RunnerKeyRule> { new RunnerKeyRule { Variable = "A_KEY", Hosts = new List<string> { "gpu.example", "box.example:8000", "127.0.0.1" } } }).Resolve(s).Decision;
                CoreAssert.Equal(c.Value, decision.Code ?? "allowed", c.Key);
            }
            return Task.CompletedTask;
        }

        private static async Task RefusedSecretsAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Policy(p => p.Endpoints = new List<string> { "127.0.0.1" });
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer refused = RunnerFixture.Offer("bad");
                refused.Subject.Endpoint = "http://other.example/v1";
                refused.Subject.Headers.Add(new RunnerHeader { Name = "X-A", Value = "Accepted" });
                await f.SendAsync(refused).ConfigureAwait(false);
                await f.ReceivedAsync<RunnerRunRefused>().ConfigureAwait(false);
                f.Executor!.Work = (c, t) => Task.FromResult(new RunnerRunResult());
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.True(f.Log.Lines.Exists(l => l.Contains("Accepted run r1", StringComparison.Ordinal)), "the log was masked");
            }
        }

        private static async Task ShortSecretsAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Executor!.Work = (c, t) => Task.FromResult(new RunnerRunResult { Outcome = RunnerRunOutcomeEnum.Failed, Code = "x", Reason = "running is a word" });
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer offer = RunnerFixture.Offer("r1");
                foreach (string word in new string[] { "runState", "runCompleted", "running", "failed", "leaseEpoch", "r1:1:1" }) offer.Subject.Headers.Add(new RunnerHeader { Name = "X-" + offer.Subject.Headers.Count, Value = word });
                await f.SendAsync(offer).ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.Equal("Failed *** is a word", end.Outcome + " " + end.Reason, "only the text is masked");
                f.NoViolations();
            }
        }

        private static async Task HeldRunsAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Executor!.Work = (c, t) => Task.FromResult(new RunnerRunResult());
                f.Policy(p => p.MaxRuns = 64);
                f.Server.Acknowledge = false;
                await f.StartAsync().ConfigureAwait(false);
                for (int i = 0; i < 205; i++)
                {
                    await f.SendAsync(RunnerFixture.Offer("r" + i)).ConfigureAwait(false);
                    // Wait for each answer, so that no more than one runs.
                    int expected = i + 1;
                    await RunnerFixture.UntilAsync(() => f.Server.Messages.Count(m => m is RunnerRunAccepted || m is RunnerRunRefused) >= expected, "an answer").ConfigureAwait(false);
                    if (i < 200) await RunnerFixture.UntilAsync(() => f.Agent!.GetStatus().Runs.Count(r => r.Finished) >= expected, "run " + i + " ends").ConfigureAwait(false);
                }
                CoreAssert.Equal(200, f.Server.Messages.OfType<RunnerRunAccepted>().Count(), "accepted");
                CoreAssert.True(f.Server.Messages.OfType<RunnerRunRefused>().All(r => r.Code == RunnerErrorCodes.AtCapacity && r.Retryable), "the rest is told to come back");
            }
        }

        private static async Task LimiterAsync(CancellationToken ct)
        {
            HostConcurrencyLimiter shared = new HostConcurrencyLimiter(1, 1);
            RunnerPauseGate gate = new RunnerPauseGate();
            RunnerGatedLimiter limiter = new RunnerGatedLimiter(gate, shared, "r1");
            gate.BeginTrial();
            using (await limiter.AcquireAsync(new ConcurrencyRequest { Host = "h" }, ct).ConfigureAwait(false)) CoreAssert.Equal(1, shared.Active, "places of one request");
            gate.EndTrial();
            CoreAssert.Equal(0, shared.Active, "it is given back");
            gate.Pause(() => { });
            gate.BeginTrial();
            Task<IDisposable> waiting = limiter.AcquireAsync(new ConcurrencyRequest { Host = "h" }, ct);
            await Task.Delay(50, ct).ConfigureAwait(false);
            CoreAssert.True(!waiting.IsCompleted && shared.Active == 0, "a paused run holds no place");
            gate.Resume();
            (await waiting.WaitAsync(TimeSpan.FromSeconds(10), ct).ConfigureAwait(false)).Dispose();
            gate.EndTrial();
            CoreAssert.Throws<ArgumentNullException>(() => new RunnerGatedLimiter(gate, null!, "r"), "null");
        }

        private static RunnerSpool Open(string folder)
        {
            return new RunnerSpool(folder, "r1", 1, new RunnerSpoolBudget(100000000), new RunnerSecrets());
        }

        private static RunnerTelemetryBatch Batch(string text)
        {
            using (System.Text.Json.JsonDocument doc = System.Text.Json.JsonDocument.Parse("\"" + text + "\""))
                return new RunnerTelemetryBatch { Records = new List<RunnerRecord> { new RunnerRecord { Attempt = 1, Sequence = 1, Kind = "trial", Data = doc.RootElement.Clone() } } };
        }

        private static Task KeysAsync(CancellationToken ct)
        {
            return InFolderAsync(folder =>
            {
                using (RunnerSpool spool = Open(folder))
                {
                    spool.Append(Batch("one"), new string[] { "a", "b" });
                    spool.Append(Batch("two"));
                    spool.Append(Batch("three"), new string[] { "c" });
                    spool.Acknowledge(3);
                    CoreAssert.Throws<ArgumentException>(() => spool.Append(Batch("x"), new string[] { "a b" }), "a key with a space");
                    CoreAssert.Equal(3L, spool.LastSequence, "nothing was written for it");
                }
                string keys = Path.Combine(folder, "keys");
                // The process stopped after the keys of message 4 and before the message.
                File.AppendAllText(keys, "\n4 never .\n5 cut");
                using (RunnerSpool spool = Open(folder))
                {
                    CoreAssert.Equal("True True True False False", String.Join(" ", new string[] { "a", "b", "c", "never", "cut" }.Select(spool.HasKey)), "keys after a restart");
                    spool.Append(Batch("four"));
                    CoreAssert.True(!spool.HasKey("never"), "message 4 is another one");
                    spool.Append(Batch("five"), new string[] { "d" });
                }
                using (RunnerSpool spool = Open(folder)) CoreAssert.Equal("False True True", spool.HasKey("never") + " " + spool.HasKey("d") + " " + spool.HasKey("a"), "after another restart");

                // A keyed message that the disk damaged before the server had it can be written again.
                string segment = Directory.EnumerateFiles(folder, "*.log").Single();
                File.WriteAllText(segment, File.ReadAllText(segment).Replace("four", "fxur", StringComparison.Ordinal));
                using (RunnerSpool spool = Open(folder)) CoreAssert.Equal("1 True", spool.DamagedMessages + " " + spool.HasKey("d"), "message 5 is whole");
                File.WriteAllText(segment, File.ReadAllText(segment).Replace("five", "fxve", StringComparison.Ordinal));
                using (RunnerSpool spool = Open(folder)) CoreAssert.True(!spool.HasKey("d") && spool.HasKey("a"), "the key of a lost message");
                return Task.CompletedTask;
            });
        }

        private static RunnerRecordWriter Writer(RunnerSpool spool, int attempt, bool content = true, long room = 100000000)
        {
            return new RunnerRecordWriter(spool, new RunnerSpoolBudget(room), new RunnerSecrets(), new MemoryRunnerLog(), attempt, content, TimeSpan.FromHours(1), () => { });
        }

        private static Task WriteOnceAsync(CancellationToken ct)
        {
            return InFolderAsync(folder =>
            {
                string key = "1:trial:a case/with \u00e9 and spaces#0";
                StringBuilder large = new StringBuilder();
                for (int i = 0; i < 200000; i++) large.Append(Waffle.Hashing.Fnv1a.Hex64(i.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                using (RunnerSpool spool = Open(folder))
                using (RunnerRecordWriter writer = Writer(spool, 1))
                {
                    CoreAssert.Equal("True False", writer.WriteOnce(key, "trial", "{}", null) + " " + writer.WriteOnce(key, "trial", "{}", null), "before it is on disk");
                    writer.Flush();
                    CoreAssert.True(!writer.WriteOnce(key, "trial", "{}", null), "after it is on disk");
                    CoreAssert.True(writer.WriteOnce("large", "trial", "\"" + large + "\"", null), "a record in parts");
                    writer.Flush();
                    CoreAssert.True(spool.LastSequence > 2 && !writer.WriteOnce("large", "trial", "{}", null), "the parts count as one");
                    CoreAssert.Equal(2, (int)writer.Records, "records");
                    foreach (string kind in new string[] { "report", "packs" }) CoreAssert.Throws<ArgumentException>(() => writer.WriteOnce("k", kind, "{}", null), kind);
                    CoreAssert.Throws<ArgumentException>(() => writer.WriteOnce("", "trial", "{}", null), "an empty key");
                    writer.WriteOnce("lost in memory", "trial", "{}", null);
                }
                using (RunnerSpool spool = Open(folder))
                using (RunnerRecordWriter writer = Writer(spool, 2))
                {
                    CoreAssert.Equal("False False", writer.WriteOnce(key, "trial", "{}", null) + " " + writer.WriteOnce("large", "trial", "{}", null), "after a restart");
                    CoreAssert.Equal(0, (int)writer.Records, "nothing new");
                }
                using (RunnerSpool spool = Open(Path.Combine(folder, "full")))
                using (RunnerRecordWriter writer = Writer(spool, 1, true, 1))
                {
                    writer.WriteOnce("k", "trial", "{\"text\":\"does not fit\"}", null);
                    CoreAssert.Equal("1", writer.DroppedRecords.ToString(System.Globalization.CultureInfo.InvariantCulture), "dropped and counted");
                }
                return Task.CompletedTask;
            });
        }

        private static Task SinkAsync(CancellationToken ct)
        {
            return InFolderAsync(async folder =>
            {
                TurnTelemetry turn = new TurnTelemetry { Id = "turn1", UserText = "PRIVATE question", FinalText = "PRIVATE answer", Index = 2 };
                turn.SetMissing(TelemetryMissingEnum.NotRecorded, "modelMs");
                TrialTelemetry trial = new TrialTelemetry { Id = "trial1", Trial = 1 };
                using (RunnerSpool spool = Open(Path.Combine(folder, "with")))
                using (RunnerRecordWriter writer = Writer(spool, 1))
                {
                    RunnerTelemetrySink sink = new RunnerTelemetrySink(writer, 1);
                    await sink.WriteAsync(new TelemetryRecord[] { turn, trial }, ct).ConfigureAwait(false);
                    // The library writes a batch again when it is not sure that it arrived.
                    await sink.WriteAsync(new TelemetryRecord[] { turn, trial }, ct).ConfigureAwait(false);
                    await sink.CompleteAsync(ct).ConfigureAwait(false);
                    writer.Flush();
                    List<RunnerRecord> records = ((RunnerTelemetryBatch)RunnerProtocol.Deserialize(spool.ReadAfter(0)!)).Records;
                    CoreAssert.Equal("telemetry Turn turn1|telemetry Trial trial1", String.Join("|", records.Select(r => r.Kind + " " + r.Data!.Value.GetProperty("kind").GetString() + " " + r.Data!.Value.GetProperty("id").GetString())), "records");
                    CoreAssert.Equal("PRIVATE answer", records[0].Data!.Value.GetProperty("finalText").GetString(), "content");
                    RunnerTelemetrySink other = new RunnerTelemetrySink(writer, 2);
                    await other.WriteAsync(new TelemetryRecord[] { trial }, ct).ConfigureAwait(false);
                    CoreAssert.Equal(3, (int)writer.Records, "another attempt sends its own");
                    await Packs.PackAssert.ThrowsAsync<ArgumentNullException>(() => sink.WriteAsync(null!, ct), "null").ConfigureAwait(false);
                    await Packs.PackAssert.ThrowsAsync<OperationCanceledException>(() => sink.WriteAsync(new TelemetryRecord[] { trial }, new CancellationToken(true)), "cancelled").ConfigureAwait(false);
                }
                using (RunnerSpool spool = Open(Path.Combine(folder, "without")))
                using (RunnerRecordWriter writer = Writer(spool, 1, false))
                {
                    await new RunnerTelemetrySink(writer, 1).WriteAsync(new TelemetryRecord[] { turn, trial }, ct).ConfigureAwait(false);
                    writer.Flush();
                    string text = spool.ReadAfter(0)!;
                    RunnerRunContext context = new RunnerRunContext { Offer = RunnerFixture.Offer("r1"), Attempt = 3, Limits = new RunnerRunLimits { TelemetryLevel = RunnerTelemetryLevelEnum.Standard } };
                    context.Offer.CaptureContent = false;
                    TelemetryOptions options = EvaluatorRunnerExecutor.Telemetry(context, new string[] { "a-secret" });
                    CoreAssert.Equal("Standard False 2 100 a-secret", options.Level + " " + options.CaptureContent + " " + options.Part + " " + options.FlushIntervalMs + " " + options.SecretValues.Single(), "options of the library");
                    CoreAssert.True(!text.Contains("PRIVATE", StringComparison.Ordinal), "content without capture: " + text);
                    System.Text.Json.JsonElement data = ((RunnerTelemetryBatch)RunnerProtocol.Deserialize(text)).Records[0].Data!.Value;
                    CoreAssert.Equal(3, data.GetProperty("missing").EnumerateObject().Count(), "the fields that are missing: " + data.GetProperty("missing"));
                    CoreAssert.Equal(data.GetProperty("missing").GetProperty("finalText").GetString()!.ToUpperInvariant(), nameof(TelemetryMissingEnum.CaptureDisabled).ToUpperInvariant(), "the reason");
                    // What was removed must read back as a record of the library.
                    CoreAssert.True(TelemetryJson.Deserialize(Encoding.UTF8.GetBytes(data.GetRawText())) is TurnTelemetry back && back.FinalText == null && back.Index == 2, "it can be read");
                }
                CoreAssert.Throws<ArgumentNullException>(() => new RunnerTelemetrySink(null!, 1), "null writer");
                using (RunnerSpool spool = Open(Path.Combine(folder, "none")))
                using (RunnerRecordWriter writer = Writer(spool, 1)) CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RunnerTelemetrySink(writer, 0), "attempt 0");
            });
        }
    }
}
