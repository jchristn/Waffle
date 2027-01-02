namespace Test.Shared.Runner
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Stub;
    using Touchstone.Core;
    using Waffle.Reporting;
    using Waffle.Runner.Agent;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Suite files that come in parts ahead of an offer, and offers that need the capability suiteChanges.
    /// </summary>
    public static class RunnerSuitePartTests
    {
        private const string _Suite = "RunnerSuiteParts";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Suite files in parts", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "OldOffer", "An offer without changed tests has the bytes that it had before", OldOfferAsync),
                new TestCaseDescriptor(_Suite, "Split", "Parts stay within the limit, keep surrogate pairs whole and give the text again", SplitAsync),
                new TestCaseDescriptor(_Suite, "Messages", "Parts and references refuse values out of range", MessagesAsync),
                new TestCaseDescriptor(_Suite, "Assembly", "Order and repetition do not matter, and a new count starts the file over", AssemblyAsync),
                new TestCaseDescriptor(_Suite, "Limits", "The limits per run and over all runs hold while parts arrive", LimitsAsync),
                new TestCaseDescriptor(_Suite, "Leases", "Parts belong to one lease, and old ones expire", LeasesAsync),
                new TestCaseDescriptor(_Suite, "Accepted", "A run gets its files whole, from parts in any order and sent twice", AcceptedAsync),
                new TestCaseDescriptor(_Suite, "Refused", "Missing parts and a wrong hash refuse the offer, and sending all again helps", RefusedAsync),
                new TestCaseDescriptor(_Suite, "TooMuch", "More than 64 MiB is refused while the parts arrive", TooMuchAsync),
                new TestCaseDescriptor(_Suite, "BrokenLink", "Parts of an earlier link are gone", BrokenLinkAsync),
                new TestCaseDescriptor(_Suite, "Cancel", "A cancel and a time limit drop the parts", CancelAsync),
                new TestCaseDescriptor(_Suite, "Restart", "After a crash the run goes on with its files, and a damaged one fails it", RestartAsync),
                new TestCaseDescriptor(_Suite, "Capability", "A runner without the capability refuses parts, references and new fields", CapabilityAsync),
                new TestCaseDescriptor(_Suite, "Evaluation", "The real executor runs a changed test and an own suite that came in parts", EvaluationAsync)
            });
        }

        private static RunnerFixture Fixture()
        {
            RunnerFixture ret = new RunnerFixture();
            ret.Executor!.Features.Add(RunnerCapabilities.SuiteChanges);
            return ret;
        }

        private static RunnerRunOffer Offer(string runId, long epoch, params string[] namesAndTexts)
        {
            RunnerRunOffer ret = RunnerFixture.Offer(runId, epoch);
            ret.Settings.SuiteRefs = new List<RunnerSuiteRef>();
            for (int i = 0; i < namesAndTexts.Length; i += 2) ret.Settings.SuiteRefs.Add(RunnerSuiteRef.For(namesAndTexts[i], namesAndTexts[i + 1]));
            return ret;
        }

        private static List<RunnerSuitePart> Parts(string runId, long epoch, string name, params string[] texts)
        {
            return texts.Select((t, i) => new RunnerSuitePart { RunId = runId, LeaseEpoch = epoch, Name = name, Index = i, Count = texts.Length, Content = t }).ToList();
        }

        private static async Task SendAsync(RunnerFixture f, IEnumerable<RunnerMessage> messages)
        {
            foreach (RunnerMessage m in messages) await f.SendAsync(m).ConfigureAwait(false);
        }

        private static Task OldOfferAsync(CancellationToken ct)
        {
            RunnerRunOffer offer = RunnerFixture.Offer("r1");
            offer.Settings.Suites.Add(new RunnerSuiteFile { Name = "own.json", Content = "{\"schemaVersion\": \"1.0\"}" });
            // Written by the commit before the capability existed.
            CoreAssert.Equal("{\"correlationId\":\"c-r1\",\"type\":\"runOffer\",\"runId\":\"r1\",\"leaseEpoch\":1,\"subject\":{\"access\":\"api\",\"provider\":\"openai\",\"endpoint\":\"http://127.0.0.1:9/v1\",\"model\":\"m\",\"auth\":\"none\",\"headers\":[],\"timeoutSeconds\":300,\"episodeTimeoutSeconds\":900,\"enableTools\":true},\"settings\":{\"dimensions\":[],\"seed\":7,\"transcripts\":\"failed\",\"redactEndpoint\":false,\"includeBuiltInSuites\":true,\"suites\":[{\"name\":\"own.json\",\"content\":\"{\\u0022schemaVersion\\u0022: \\u00221.0\\u0022}\"}]},\"packs\":[],\"telemetryLevel\":\"full\",\"captureContent\":true}", RunnerProtocol.Serialize(offer), "bytes of the offer");
            return Task.CompletedTask;
        }

        private static Task SplitAsync(CancellationToken ct)
        {
            string pairs = String.Concat(Enumerable.Repeat("a\U0001F9C7", 300000));
            string quotes = new string('"', 700000);
            string mixed = String.Concat(Enumerable.Range(0, 400000).Select(i => (char)(1 + i % 0xD000)));
            foreach (string text in new string[] { "x", "\n", new string(' ', 3000000), pairs, quotes, mixed, new string('\\', 900000), "\uD83E" })
            {
                List<RunnerSuitePart> parts = RunnerSuitePart.Split("r", 2, new string('\u00e9', 256), text);
                CoreAssert.Equal(text, String.Concat(parts.Select(p => p.Content)), "joined");
                for (int i = 0; i < parts.Count; i++)
                {
                    CoreAssert.Equal("r 2 " + i + " " + parts.Count, parts[i].RunId + " " + parts[i].LeaseEpoch + " " + parts[i].Index + " " + parts[i].Count, "place");
                    parts[i].CorrelationId = new string('\u00e9', 128);
                    string json = RunnerProtocol.Serialize(parts[i]);
                    CoreAssert.True(Encoding.UTF8.GetByteCount(json) <= RunnerProtocol.MaxSuitePartBytes, "size of a part");
                    if (text.Length > 1) CoreAssert.Equal(parts[i].Content, ((RunnerSuitePart)RunnerProtocol.Deserialize(json)).Content, "read again");
                }
            }
            CoreAssert.True(RunnerSuitePart.Split("r", 1, "n", pairs).Count > 1, "the pairs need several parts");
            CoreAssert.Throws<ArgumentNullException>(() => RunnerSuitePart.Split(null!, 1, "n", "x"), "run");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => RunnerSuitePart.Split("r", 0, "n", "x"), "epoch");
            CoreAssert.Throws<ArgumentNullException>(() => RunnerSuitePart.Split("r", 1, null!, "x"), "name");
            CoreAssert.Throws<ArgumentNullException>(() => RunnerSuitePart.Split("r", 1, "n", null!), "text");
            CoreAssert.Throws<ArgumentException>(() => RunnerSuitePart.Split("r", 1, "n", ""), "empty text");
            return Task.CompletedTask;
        }

        private static Task MessagesAsync(CancellationToken ct)
        {
            CoreAssert.Throws<ArgumentException>(() => new RunnerSuitePart { RunId = "../x" }, "run");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RunnerSuitePart { LeaseEpoch = 0 }, "epoch");
            CoreAssert.Throws<ArgumentNullException>(() => new RunnerSuitePart { Name = null! }, "null name");
            CoreAssert.Throws<ArgumentException>(() => new RunnerSuitePart { Name = new string('x', 257) }, "long name");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RunnerSuitePart { Index = -1 }, "index");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RunnerSuitePart { Index = 1024 }, "large index");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RunnerSuitePart { Count = 0 }, "count");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RunnerSuitePart { Count = 1025 }, "large count");
            CoreAssert.Throws<ArgumentNullException>(() => new RunnerSuitePart { Content = null! }, "null content");
            CoreAssert.Throws<ArgumentException>(() => new RunnerSuitePart { Content = "" }, "empty content");
            CoreAssert.Throws<ArgumentException>(() => new RunnerSuitePart { Content = new string('x', 1048577) }, "long content");
            RunnerSuitePart part = Parts("r", 1, "n", "x").Single();
            part.Index = 1;
            CoreAssert.Equal(RunnerErrorCodes.InvalidMessage, CoreAssert.Throws<RunnerProtocolException>(() => RunnerProtocol.Serialize(part), "index at the count").Code, "code");
            RunnerSuitePart large = Parts("r", 1, "n", new string('"', 300000)).Single();
            CoreAssert.Equal(RunnerErrorCodes.MessageTooLarge, CoreAssert.Throws<RunnerProtocolException>(() => RunnerProtocol.Serialize(large), "a part above 1 MiB").Code, "code when writing");
            string raw = "{\"type\":\"suitePart\",\"runId\":\"r\",\"leaseEpoch\":1,\"name\":\"n\",\"index\":0,\"count\":1,\"content\":\"" + String.Concat(Enumerable.Repeat("\\u0022", 200000)) + "\"}";
            CoreAssert.Equal(RunnerErrorCodes.MessageTooLarge, CoreAssert.Throws<RunnerProtocolException>(() => RunnerProtocol.Deserialize(raw), "a part above 1 MiB").Code, "code when reading");

            CoreAssert.Throws<ArgumentNullException>(() => new RunnerSuiteRef { Name = null! }, "null name of a reference");
            CoreAssert.Throws<ArgumentException>(() => new RunnerSuiteRef { Sha256 = "x" }, "hash");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RunnerSuiteRef { Bytes = 0 }, "no bytes");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RunnerSuiteRef { Bytes = 67108865 }, "too many bytes");
            CoreAssert.Throws<ArgumentNullException>(() => RunnerSuiteRef.For("n", null!), "null text");
            CoreAssert.Equal(3L, RunnerSuiteRef.For("n", "\u20ac").Bytes, "bytes, not characters");
            CoreAssert.Equal("2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824", RunnerSuiteRef.For("n", "hello").Sha256, "hash of a known text");
            CoreAssert.Throws<ArgumentException>(() => new RunnerRunSettings { SuiteRefs = Enumerable.Range(0, 513).Select(i => RunnerSuiteRef.For("n" + i, "x")).ToList() }, "513 files");
            CoreAssert.Throws<ArgumentException>(() => new RunnerRunSettings { SuiteRefs = new List<RunnerSuiteRef> { null! } }, "a null file");
            RunnerRunOffer twice = Offer("r", 1, "n", "x", "n", "y");
            CoreAssert.Throws<RunnerProtocolException>(() => RunnerProtocol.Serialize(twice), "a name twice");
            RunnerRunOffer both = Offer("r", 1, "n", "x");
            both.Settings.Suites.Add(new RunnerSuiteFile { Name = "n", Content = "{}" });
            CoreAssert.Throws<RunnerProtocolException>(() => RunnerProtocol.Serialize(both), "a name in both lists");
            return Task.CompletedTask;
        }

        private static string Joined(RunnerSuiteParts parts, string runId, long epoch, string name, string expected)
        {
            RunnerSuiteUpload? upload = parts.Take(runId, epoch);
            Waffle.Runner.Policy.RunnerDecision decision = RunnerSuiteParts.Join(new List<RunnerSuiteRef> { RunnerSuiteRef.For(name, expected) }, upload, out List<byte[]> files);
            return decision.Allowed ? Encoding.UTF8.GetString(files.Single()) : decision.Code + " " + decision.Retryable;
        }

        private static Task AssemblyAsync(CancellationToken ct)
        {
            RunnerSuiteParts parts = new RunnerSuiteParts();
            List<RunnerSuitePart> abc = Parts("r", 1, "n", "a", "b\u20ac", "c");
            foreach (int i in new int[] { 2, 0, 0, 1, 2 }) CoreAssert.True(parts.Add(abc[i]) == null, "part " + i);
            CoreAssert.Equal(6L, parts.Bytes, "repeated parts take no more room");
            CoreAssert.Equal("ab\u20acc", Joined(parts, "r", 1, "n", "ab\u20acc"), "out of order and twice");
            CoreAssert.Equal(0L, parts.Bytes, "nothing is left");
            CoreAssert.Equal("suiteFilesIncomplete True", Joined(parts, "r", 1, "n", "ab\u20acc"), "taken only once");

            foreach (RunnerSuitePart p in Parts("r", 1, "n", "old", "old", "old")) parts.Add(p);
            foreach (RunnerSuitePart p in Parts("r", 1, "n", "new", "er")) parts.Add(p);
            CoreAssert.Equal(5L, parts.Bytes, "the old file made room");
            CoreAssert.Equal("newer", Joined(parts, "r", 1, "n", "newer"), "another count starts over");

            parts.Add(abc[0]);
            parts.Add(abc[2]);
            CoreAssert.Equal("suiteFilesIncomplete True", Joined(parts, "r", 1, "n", "ab\u20acc"), "a part is missing");
            foreach (RunnerSuitePart p in abc) parts.Add(p);
            CoreAssert.Equal("suiteFilesIncomplete True", Joined(parts, "r", 1, "n", "ab\u20acd"), "wrong hash");
            foreach (RunnerSuitePart p in abc) parts.Add(p);
            CoreAssert.Equal("suiteFilesIncomplete True", Joined(parts, "r", 1, "other", "ab\u20acc"), "another name");
            CoreAssert.Throws<ArgumentNullException>(() => parts.Add(null!), "null part");
            CoreAssert.Throws<ArgumentNullException>(() => RunnerSuiteParts.Join(null!, null, out List<byte[]> _), "null files");
            CoreAssert.Throws<ArgumentNullException>(() => parts.Take(null!, 1), "null run");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => parts.Expire(TimeSpan.Zero), "no time");
            return Task.CompletedTask;
        }

        private static Task LimitsAsync(CancellationToken ct)
        {
            string mib = new string('x', 1048576);
            RunnerSuiteParts parts = new RunnerSuiteParts();
            for (int run = 0; run < 2; run++)
                for (int i = 0; i < 64; i++) CoreAssert.True(parts.Add(new RunnerSuitePart { RunId = "r" + run, Name = "n", Index = i, Count = 100, Content = mib }) == null, "within 64 MiB");
            CoreAssert.Equal(RunnerErrorCodes.Busy, parts.Add(Parts("r2", 1, "n", "x").Single()), "over all runs");
            CoreAssert.True(parts.Add(new RunnerSuitePart { RunId = "r0", Name = "n", Index = 3, Count = 100, Content = mib }) == null, "the same part fits");
            CoreAssert.Equal(RunnerErrorCodes.SuiteFilesTooLarge, parts.Add(new RunnerSuitePart { RunId = "r0", Name = "m", Content = "x" }), "one byte more");
            CoreAssert.Equal(64L * 1048576, parts.Bytes, "a run that is too large holds nothing");
            CoreAssert.True(parts.Add(new RunnerSuitePart { RunId = "r0", Name = "m", Content = "x" }) == null, "it is said once");
            CoreAssert.Equal(64L * 1048576, parts.Bytes, "and later parts are not kept");
            CoreAssert.Equal("suiteFilesTooLarge False", Joined(parts, "r0", 1, "m", "x"), "its offer is refused");
            CoreAssert.True(parts.Add(Parts("r2", 1, "n", "x").Single()) == null, "there is room again");
            parts.Clear();
            CoreAssert.Equal(0L, parts.Bytes, "cleared");

            for (int i = 0; i < 512; i++) CoreAssert.True(parts.Add(Parts("r", 1, "n" + i, "x").Single()) == null, "file " + i);
            CoreAssert.Equal(RunnerErrorCodes.SuiteFilesTooLarge, parts.Add(Parts("r", 1, "one more", "x").Single()), "513 files");
            parts.Clear();
            for (int i = 0; i < 64; i++) CoreAssert.True(parts.Add(Parts("r" + i, 1, "n", "x").Single()) == null, "run " + i);
            CoreAssert.Equal(RunnerErrorCodes.Busy, parts.Add(Parts("more", 1, "n", "x").Single()), "65 runs");
            List<RunnerSuiteRef> two = new List<RunnerSuiteRef> { new RunnerSuiteRef { Name = "a", Sha256 = new string('0', 64), Bytes = 67108864 }, RunnerSuiteRef.For("b", "x") };
            CoreAssert.Equal(RunnerErrorCodes.SuiteFilesTooLarge, RunnerSuiteParts.Join(two, null, out List<byte[]> _).Code, "an offer that names too much");
            return Task.CompletedTask;
        }

        private static async Task LeasesAsync(CancellationToken ct)
        {
            RunnerSuiteParts parts = new RunnerSuiteParts();
            parts.Add(Parts("r", 2, "n", "two").Single());
            CoreAssert.Equal(RunnerErrorCodes.StaleLease, parts.Add(Parts("r", 1, "n", "one").Single()), "an older lease");
            CoreAssert.True(parts.Take("r", 1) == null && parts.Bytes == 3, "an older offer leaves the parts of the newer one");
            CoreAssert.True(parts.Add(Parts("r", 3, "n", "three").Single()) == null && parts.Bytes == 5, "a newer lease replaces the older one");
            CoreAssert.True(parts.Take("r", 4) == null && parts.Bytes == 0, "a newer offer drops older parts");
            parts.Add(Parts("old", 1, "n", "x").Single());
            await Task.Delay(300, ct).ConfigureAwait(false);
            parts.Add(Parts("new", 1, "n", "x").Single());
            CoreAssert.Equal("old", String.Join(",", parts.Expire(TimeSpan.FromMilliseconds(250))), "expired");
            CoreAssert.Equal(1L, parts.Bytes, "the other stays");
        }

        private static async Task AcceptedAsync(CancellationToken ct)
        {
            using (RunnerFixture f = Fixture())
            {
                await f.StartAsync().ConfigureAwait(false);
                f.Executor!.Work = ScriptedRunnerExecutor.WaitAsync;
                string large = "{ \"x\": \"" + String.Concat(Enumerable.Repeat("\U0001F9C7\"", 250000)) + "\" }\n";
                List<RunnerSuitePart> parts = RunnerSuitePart.Split("r1", 1, "../../../evil.json", large);
                CoreAssert.True(parts.Count > 2, "several parts");
                parts.Reverse();
                await SendAsync(f, parts.Concat(parts.Take(1)).Concat(Parts("r1", 1, "b.json", "{", "}\n"))).ConfigureAwait(false);
                RunnerRunOffer offer = Offer("r1", 1, "../../../evil.json", large, "b.json", "{}\n");
                await f.SendAsync(offer).ConfigureAwait(false);
                await f.ReceivedAsync<RunnerRunAccepted>().ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Executor.Runs.Count == 1, "the run starts").ConfigureAwait(false);
                RunnerRunContext run = f.Executor.Runs[0];
                CoreAssert.Equal("../../../evil.json,b.json", String.Join(",", run.SuiteFiles.Select(s => s.Path)), "names in the order of the offer");
                CoreAssert.True(run.SuiteFiles[0].Content == large && run.SuiteFiles[1].Content == "{}\n", "texts");
                List<string> written = Directory.EnumerateFiles(f.Folder, "*.json", SearchOption.AllDirectories).Where(p => Path.GetFileName(Path.GetDirectoryName(p)) == "suites").Select(p => Path.GetFileName(p)).OrderBy(n => n, StringComparer.Ordinal).ToList();
                CoreAssert.Equal("0.json,1.json", String.Join(",", written), "the names of the server are no paths");
                // The same offer again needs no parts, and parts for it are ignored.
                await SendAsync(f, new List<RunnerMessage> { parts[0], offer }).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Server.Messages.OfType<RunnerRunAccepted>().Count() == 2, "it is accepted again").ConfigureAwait(false);
                CoreAssert.Equal(1, f.Executor.Runs.Count, "and not started twice");
                await f.SendAsync(new RunnerRunCancel { RunId = "r1", LeaseEpoch = 1 }).ConfigureAwait(false);
                await f.EndAsync("r1").ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => !Directory.Exists(run.WorkFolder), "the files go with the run").ConfigureAwait(false);
                CoreAssert.True(!f.Server.Messages.OfType<RunnerErrorMessage>().Any(), "no errors");
            }
        }

        private static async Task<RunnerRunRefused> RefusalAsync(RunnerFixture f, int number)
        {
            await RunnerFixture.UntilAsync(() => f.Server.Messages.OfType<RunnerRunRefused>().Count() >= number, "refusal " + number).ConfigureAwait(false);
            return f.Server.Messages.OfType<RunnerRunRefused>().ElementAt(number - 1);
        }

        private static async Task RefusedAsync(CancellationToken ct)
        {
            using (RunnerFixture f = Fixture())
            {
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer offer = Offer("r1", 1, "n", "abc");
                await f.SendAsync(offer).ConfigureAwait(false);
                RunnerRunRefused none = await RefusalAsync(f, 1).ConfigureAwait(false);
                CoreAssert.Equal("suiteFilesIncomplete True The suite file 'n' did not arrive.", none.Code + " " + none.Retryable + " " + none.Reason, "no part");
                List<RunnerSuitePart> parts = Parts("r1", 1, "n", "a", "b", "c");
                await SendAsync(f, new List<RunnerMessage> { parts[0], parts[2], offer }).ConfigureAwait(false);
                CoreAssert.Equal("The suite file 'n' arrived without part 2 of 3.", (await RefusalAsync(f, 2).ConfigureAwait(false)).Reason, "a part is missing");
                // The parts from before were dropped with the refusal.
                await SendAsync(f, new List<RunnerMessage> { parts[1], offer }).ConfigureAwait(false);
                CoreAssert.Equal("The suite file 'n' arrived without part 1 of 3.", (await RefusalAsync(f, 3).ConfigureAwait(false)).Reason, "only the late part");
                await SendAsync(f, Parts("r1", 1, "n", "a", "b", "x").Concat(new List<RunnerMessage> { offer })).ConfigureAwait(false);
                RunnerRunRefused wrong = await RefusalAsync(f, 4).ConfigureAwait(false);
                CoreAssert.Equal("suiteFilesIncomplete True The suite file 'n' is not the one that the offer describes.", wrong.Code + " " + wrong.Retryable + " " + wrong.Reason, "wrong hash");
                await SendAsync(f, Parts("r1", 1, "n", "a", "b", "c", "d").Concat(new List<RunnerMessage> { offer })).ConfigureAwait(false);
                CoreAssert.Equal(RunnerErrorCodes.SuiteFilesIncomplete, (await RefusalAsync(f, 5).ConfigureAwait(false)).Code, "wrong length");
                CoreAssert.Equal(0, f.Executor!.Runs.Count, "nothing ran");
                await SendAsync(f, parts.Concat(new List<RunnerMessage> { offer })).ConfigureAwait(false);
                CoreAssert.Equal(RunnerRunOutcomeEnum.Completed, (await f.EndAsync("r1").ConfigureAwait(false)).Outcome, "all parts again");
            }
        }

        private static async Task TooMuchAsync(CancellationToken ct)
        {
            using (RunnerFixture f = Fixture())
            {
                await f.StartAsync().ConfigureAwait(false);
                string text = new string('x', 1000000);
                for (int i = 0; i < 68; i++) await f.SendAsync(new RunnerSuitePart { RunId = "r1", Name = "n", Index = i, Count = 68, Content = text }).ConfigureAwait(false);
                RunnerErrorMessage error = await f.ReceivedAsync<RunnerErrorMessage>().ConfigureAwait(false);
                CoreAssert.Equal("suiteFilesTooLarge r1", error.Code + " " + error.RunId, "said before the offer");
                await f.SendAsync(Offer("r1", 1, "n", "abc")).ConfigureAwait(false);
                RunnerRunRefused refused = await RefusalAsync(f, 1).ConfigureAwait(false);
                CoreAssert.Equal("suiteFilesTooLarge False", refused.Code + " " + refused.Retryable, "the offer");
                CoreAssert.Equal(1, f.Server.Messages.OfType<RunnerErrorMessage>().Count(), "one error");
            }
        }

        private static async Task BrokenLinkAsync(CancellationToken ct)
        {
            using (RunnerFixture f = Fixture())
            {
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer offer = Offer("r1", 1, "n", "ab");
                List<RunnerSuitePart> parts = Parts("r1", 1, "n", "a", "b");
                // The error answers a cancel, so the part before it was handled.
                await SendAsync(f, new List<RunnerMessage> { parts[0], new RunnerRunCancel { RunId = "other", LeaseEpoch = 1 } }).ConfigureAwait(false);
                await f.ReceivedAsync<RunnerErrorMessage>().ConfigureAwait(false);
                int links = f.Server.Messages.OfType<RunnerHandshake>().Count();
                f.Server.Link().Drop();
                await RunnerFixture.UntilAsync(() => f.Server.Messages.OfType<RunnerHandshake>().Count() > links, "a new link").ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Agent!.GetStatus().Link == Waffle.Runner.Link.RunnerLinkStateEnum.Connected, "it is open").ConfigureAwait(false);
                await SendAsync(f, new List<RunnerMessage> { parts[1], offer }).ConfigureAwait(false);
                CoreAssert.Equal("The suite file 'n' arrived without part 1 of 2.", (await RefusalAsync(f, 1).ConfigureAwait(false)).Reason, "the first part went with its link");
            }
        }

        private static async Task CancelAsync(CancellationToken ct)
        {
            using (RunnerFixture f = Fixture())
            {
                f.Timings.SuitePartsTimeout = TimeSpan.FromMilliseconds(400);
                await f.StartAsync().ConfigureAwait(false);
                List<RunnerSuitePart> parts = Parts("r1", 1, "n", "a", "b");
                await SendAsync(f, new List<RunnerMessage> { parts[0], new RunnerRunCancel { RunId = "r1", LeaseEpoch = 1 }, parts[1], Offer("r1", 1, "n", "ab") }).ConfigureAwait(false);
                CoreAssert.Equal(RunnerErrorCodes.UnknownRun, (await f.ReceivedAsync<RunnerErrorMessage>().ConfigureAwait(false)).Code, "the runner does not hold the run");
                CoreAssert.Equal("The suite file 'n' arrived without part 1 of 2.", (await RefusalAsync(f, 1).ConfigureAwait(false)).Reason, "the cancel dropped the first part");
                await SendAsync(f, parts).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Log.Lines.Exists(l => l.Contains("were dropped, because no offer came", StringComparison.Ordinal)), "the time limit").ConfigureAwait(false);
                await f.SendAsync(Offer("r1", 1, "n", "ab")).ConfigureAwait(false);
                CoreAssert.Equal("The suite file 'n' did not arrive.", (await RefusalAsync(f, 2).ConfigureAwait(false)).Reason, "after the time limit");
            }
        }

        private static async Task RestartAsync(CancellationToken ct)
        {
            using (RunnerFixture f = Fixture())
            {
                f.Executor!.Work = ScriptedRunnerExecutor.WaitAsync;
                f.Policy(p => p.MaxRuns = 2);
                await f.StartAsync().ConfigureAwait(false);
                foreach (string id in new string[] { "good", "bad" })
                    await SendAsync(f, Parts(id, 1, "n", "a", id).Concat(new List<RunnerMessage> { Offer(id, 1, "n", "a" + id) })).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Executor.Runs.Count == 2, "both run").ConfigureAwait(false);
                await f.CrashAsync().ConfigureAwait(false);
                string damaged = Directory.EnumerateFiles(f.Folder, "0.json", SearchOption.AllDirectories).Single(p => File.ReadAllText(p) == "abad");
                File.WriteAllText(damaged, "abax");
                f.Executor.Work = (context, token) => Task.FromResult(new RunnerRunResult { Outcome = RunnerRunOutcomeEnum.Completed });
                await f.StartAsync().ConfigureAwait(false);
                CoreAssert.Equal(RunnerRunOutcomeEnum.Completed, (await f.EndAsync("good").ConfigureAwait(false)).Outcome, "the run goes on");
                CoreAssert.Equal("agood", f.Executor.Runs.Last().SuiteFiles.Single().Content, "with its file");
                RunnerRunCompleted bad = await f.EndAsync("bad").ConfigureAwait(false);
                CoreAssert.Equal("Failed suiteFilesIncomplete", bad.Outcome + " " + bad.Code, "a damaged file");
                CoreAssert.Equal(3, f.Executor.Runs.Count, "and it did not run");
            }
        }

        private static async Task CapabilityAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                await f.StartAsync().ConfigureAwait(false);
                CoreAssert.True(!f.Server.Messages.OfType<RunnerHandshake>().First().Capabilities.Contains(RunnerCapabilities.SuiteChanges), "not announced");
                await SendAsync(f, Parts("r1", 1, "n", "x").Concat(new List<RunnerMessage> { Offer("r1", 1, "n", "x") })).ConfigureAwait(false);
                CoreAssert.Equal(RunnerErrorCodes.Unsupported, (await f.ReceivedAsync<RunnerErrorMessage>().ConfigureAwait(false)).Code, "a part");
                CoreAssert.Equal("unsupported This runner does not support 'suiteChanges'.", (await RefusalAsync(f, 1).ConfigureAwait(false)).Code + " " + (await RefusalAsync(f, 1).ConfigureAwait(false)).Reason, "a reference");
                RunnerRunOffer inline = RunnerFixture.Offer("r2");
                inline.Settings.Suites.Add(new RunnerSuiteFile { Name = "c.json", Content = "{\"changes\":1}" });
                await f.SendAsync(inline).ConfigureAwait(false);
                CoreAssert.Equal(RunnerErrorCodes.Unsupported, (await RefusalAsync(f, 2).ConfigureAwait(false)).Code, "a suite file with a change");
                inline = RunnerFixture.Offer("r3");
                inline.Settings.Suites.Add(new RunnerSuiteFile { Name = "c.json", Content = "{\"schemaVersion\":\"1.0\"}" });
                await f.SendAsync(inline).ConfigureAwait(false);
                CoreAssert.Equal(RunnerRunOutcomeEnum.Completed, (await f.EndAsync("r3").ConfigureAwait(false)).Outcome, "an old suite file");
            }
            CoreAssert.True(new EvaluatorRunnerExecutor().Capabilities.Contains(RunnerCapabilities.SuiteChanges), "the real executor has it");
        }

        private static async Task EvaluationAsync(CancellationToken ct)
        {
            const string text = """
                { "changes": 1, "suite": "output", "baseVersion": 4, "templates": [ { "id": "output.json.bare", "subDimension": "output.json", "kind": "standard", "requires": [ "text" ], "casesOnly": true, "generator": "outputJsonBare",
                  "cases": [ { "id": "one", "prompt": "Say one with {{braces}}.", "reference": "ANSWER: one", "graders": [ { "type": "exactAnswer", "checks": [ { "id": "is-one", "expected": [ "one" ] } ] } ] } ] } ] }
                """;
            using (StubModelServer model = new StubModelServer(r => StubReply.Text("ANSWER: one")))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer offer = Offer("r1", 1, "changes.json", text);
                offer.Subject.Endpoint = model.OpenAiEndpoint.AbsoluteUri;
                offer.Settings.Dimensions = new List<string> { "output.json.bare" };
                offer.Settings.Trials = 1;
                await SendAsync(f, RunnerSuitePart.Split("r1", 1, "changes.json", text).Concat(new List<RunnerMessage> { offer })).ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.Equal(RunnerRunOutcomeEnum.Completed, end.Outcome, "end: " + end.Reason);
                EvaluationReport report = JsonReportWriter.Deserialize(f.Server.Records("r1").Single(r => r.Kind == "report").Data!.Value.GetRawText());
                CoreAssert.Equal("output.json.bare/c-one 1", String.Join(",", report.Cases.Select(c => c.CaseId + " " + c.Score)), "the own case ran");
                SuiteInfo info = report.Suites.Single(s => s.Id == "output");
                CoreAssert.Equal("output.json.bare server", String.Join(",", info.ChangedTests!) + " " + String.Join(",", info.ChangesSources!), "the report says what was changed");
                CoreAssert.True(model.Requests.Any(r => r.LastUserText.Contains("{{braces}}", StringComparison.Ordinal)), "braces are literal");
            }
        }
    }
}
