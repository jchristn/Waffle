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
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Text.Json.Serialization.Metadata;
    using Waffle.Runner;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// The messages, their limits and docs/RUNNER_PROTOCOL.md.
    /// </summary>
    public static class RunnerProtocolTests
    {
        private const string _Suite = "RunnerProtocol";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Runner protocol", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Examples", "Every example in the document is read and written without loss", ExamplesAsync),
                new TestCaseDescriptor(_Suite, "Fields", "The field tables list exactly the fields of the classes", FieldsAsync),
                new TestCaseDescriptor(_Suite, "Codes", "The document lists exactly the error codes, capabilities and message types", CodesAsync),
                new TestCaseDescriptor(_Suite, "Timings", "The default timings and limits are those in the document", TimingsAsync),
                new TestCaseDescriptor(_Suite, "Malformed", "Malformed messages always give a protocol error and never another exception", MalformedAsync),
                new TestCaseDescriptor(_Suite, "Oversized", "Messages above the limit are refused in both directions", OversizedAsync),
                new TestCaseDescriptor(_Suite, "Versions", "Major versions must match", VersionsAsync),
                new TestCaseDescriptor(_Suite, "UnknownFields", "Unknown fields are ignored", UnknownFieldsAsync),
                new TestCaseDescriptor(_Suite, "Setters", "Setters refuse null and values out of range and clamp measurements", SettersAsync),
                new TestCaseDescriptor(_Suite, "AssemblerLimit", "Parts that wait for others are limited together, and finished records give their room back", AssemblerLimitAsync),
                new TestCaseDescriptor(_Suite, "Assembler", "Large records are split and joined in any order, with damage and size limits", AssemblerAsync)
            });
        }

        private static string Document()
        {
            string root = RepoPaths.FindRoot() ?? throw new InvalidOperationException("The repository was not found.");
            return File.ReadAllText(Path.Combine(root, "docs", "RUNNER_PROTOCOL.md")).Replace("\r\n", "\n", StringComparison.Ordinal);
        }

        private static Dictionary<string, string> Sections(string from, string to)
        {
            string text = Document();
            int start = text.IndexOf("\n## " + from + "\n", StringComparison.Ordinal);
            int end = to.Length < 1 ? text.Length : text.IndexOf("\n## " + to + "\n", StringComparison.Ordinal);
            CoreAssert.True(start > 0 && end > start, "section " + from + " was not found");
            return text.Substring(start, end - start).Split("\n### ").Skip(1).ToDictionary(s => s.Substring(0, s.IndexOf('\n')), s => s, StringComparer.Ordinal);
        }

        private static List<string> FirstColumn(string section)
        {
            return section.Split('\n').Where(l => l.StartsWith("| `", StringComparison.Ordinal)).Select(l => l.Split('`')[1]).ToList();
        }

        private static List<string> Examples(string section)
        {
            return section.Split("```json\n").Skip(1).Select(p => p.Substring(0, p.IndexOf("```", StringComparison.Ordinal))).ToList();
        }

        private static Dictionary<string, string> MessageExamples()
        {
            Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> s in Sections("Messages from the server", "Messages from the runner").Concat(Sections("Messages from the runner", "Objects")))
                ret[s.Key] = Examples(s.Value).First();
            return ret;
        }

        private static void Contained(JsonNode? expected, JsonNode? actual, string where)
        {
            if (expected is JsonObject obj)
            {
                CoreAssert.True(actual is JsonObject, where + " is not an object");
                foreach (KeyValuePair<string, JsonNode?> p in obj) if (p.Value != null) Contained(p.Value, ((JsonObject)actual!)[p.Key], where + "." + p.Key);
                return;
            }
            if (expected is JsonArray array)
            {
                CoreAssert.True(actual is JsonArray && ((JsonArray)actual).Count == array.Count, where + " has another length");
                for (int i = 0; i < array.Count; i++) Contained(array[i], ((JsonArray)actual!)[i], where + "[" + i + "]");
                return;
            }
            CoreAssert.Equal(expected?.ToJsonString(), actual?.ToJsonString(), where);
        }

        private static Task ExamplesAsync(CancellationToken ct)
        {
            Dictionary<string, string> examples = MessageExamples();
            CoreAssert.Equal(23, examples.Count, "messages with an example");
            foreach (KeyValuePair<string, string> e in examples)
            {
                RunnerMessage message = RunnerProtocol.Deserialize(e.Value);
                CoreAssert.Equal(e.Key, message.Type, "type of the example");
                string written = RunnerProtocol.Serialize(message);
                Contained(JsonNode.Parse(e.Value), JsonNode.Parse(written), e.Key);
                CoreAssert.Equal(written, RunnerProtocol.Serialize(RunnerProtocol.Deserialize(written)), "second round of " + e.Key);
            }
            return Task.CompletedTask;
        }

        private static void SameFields(string name, string section, Type type)
        {
            JsonTypeInfo info = RunnerJsonContext.Default.GetTypeInfo(type) ?? throw new InvalidOperationException("No JSON metadata for " + type.Name);
            string[] common = new string[] { "type", "correlationId", "traceParent" };
            string expected = String.Join(",", info.Properties.Select(p => p.Name).Where(n => !typeof(RunnerMessage).IsAssignableFrom(type) || !common.Contains(n)).OrderBy(n => n, StringComparer.Ordinal));
            string actual = String.Join(",", FirstColumn(section).OrderBy(n => n, StringComparer.Ordinal));
            CoreAssert.Equal(expected, actual, "fields of " + name);
            foreach (JsonPropertyInfo p in info.Properties.Where(p => p.IsRequired))
                CoreAssert.True(section.Contains("| `" + p.Name + "` |", StringComparison.Ordinal) && section.Split('\n').Single(l => l.StartsWith("| `" + p.Name + "` |", StringComparison.Ordinal)).Split('|')[3].Trim() == "yes", name + "." + p.Name + " is required but the document does not say so");
        }

        private static Task FieldsAsync(CancellationToken ct)
        {
            Dictionary<string, string> examples = MessageExamples();
            foreach (KeyValuePair<string, string> s in Sections("Messages from the server", "Messages from the runner").Concat(Sections("Messages from the runner", "Objects")))
                SameFields(s.Key, s.Value, RunnerProtocol.Deserialize(examples[s.Key]).GetType());
            Dictionary<string, string> objects = Sections("Objects", "");
            Type[] types = new Type[] { typeof(RunnerActiveRun), typeof(RunnerKeptRun), typeof(RunnerRunInstruction), typeof(RunnerPackRef), typeof(RunnerSuiteFile), typeof(RunnerSuiteRef), typeof(RunnerHeader), typeof(RunnerSubject), typeof(RunnerJudge), typeof(RunnerRunSettings), typeof(RunnerRunLimits), typeof(RunnerRecordChunk), typeof(RunnerRecord) };
            CoreAssert.Equal(String.Join(",", types.Select(t => t.Name).OrderBy(n => n, StringComparer.Ordinal)), String.Join(",", objects.Keys.OrderBy(n => n, StringComparer.Ordinal)), "objects");
            foreach (Type t in types) SameFields(t.Name, objects[t.Name], t);
            return Task.CompletedTask;
        }

        private static string Between(string from, string to)
        {
            string text = Document();
            int start = text.IndexOf("\n## " + from + "\n", StringComparison.Ordinal);
            return text.Substring(start, text.IndexOf("\n## " + to + "\n", StringComparison.Ordinal) - start);
        }

        private static Task CodesAsync(CancellationToken ct)
        {
            CoreAssert.Equal(Joined(RunnerErrorCodes.All), Joined(FirstColumn(Between("Error codes", "What the server must do"))), "error codes");
            CoreAssert.Equal(Joined(RunnerCapabilities.All), Joined(FirstColumn(Between("Capabilities", "Messages"))), "capabilities");
            List<string> types = Between("Messages", "Leases and offers").Split('\n').Where(l => l.StartsWith("| [`", StringComparison.Ordinal)).Select(l => l.Split('`')[1]).ToList();
            CoreAssert.Equal(Joined(MessageExamples().Keys), Joined(types), "message types");
            foreach (string line in Between("Messages", "Leases and offers").Split('\n').Where(l => l.StartsWith("| [`", StringComparison.Ordinal)))
            {
                RunnerMessage m = RunnerProtocol.Deserialize(MessageExamples()[line.Split('`')[1]]);
                CoreAssert.Equal(m is RunnerSequencedMessage, line.Split('|')[3].Trim() == "yes", "sequenced: " + m.Type);
            }
            return Task.CompletedTask;
        }

        private static string Joined(IEnumerable<string> names)
        {
            return String.Join(",", names.OrderBy(n => n, StringComparer.Ordinal));
        }

        private static Task TimingsAsync(CancellationToken ct)
        {
            RunnerTimings t = new RunnerTimings();
            string actual = String.Join(" ", new TimeSpan[] { t.HandshakeTimeout, t.ConnectTimeout, t.HeartbeatInterval, t.BusyHeartbeatInterval, t.DeadLinkTimeout, t.DropDelay, t.FirstRefusalDelay, t.LongestRefusalDelay, t.AcknowledgementTimeout, t.CloseTimeout, t.BatchInterval, t.TestTimeout, t.MinuteLength, t.StopTimeout, t.SuitePartsTimeout }
                .Select(x => x.TotalSeconds.ToString(CultureInfo.InvariantCulture)));
            CoreAssert.Equal("15 15 15 2 45 3 10 300 60 5 1 60 60 30 300", actual, "seconds");
            string table = Between("Timings and limits", "Keys and policy");
            foreach (string line in new string[] { "| Handshake and its answer | 15 seconds each |", "| Heartbeat interval | 15 seconds |", "| Heartbeat interval while a run is active | 2 seconds |", "| Retry after a drop | 3 seconds |", "| Retry after a refusal | 10 seconds, doubling to 5 minutes |", "| Unacknowledged messages sent again | after 60 seconds |", "| Largest message | 2 MiB |", "| Largest `suitePart` | 1 MiB |", "| Suite files in parts for a run | 512 files and 64 MiB |", "| Suite files in parts for all runs that wait for an offer | 64 runs and 128 MiB |", "| Parts of suite files dropped without an offer | after 5 minutes |" })
                CoreAssert.True(table.Contains(line, StringComparison.Ordinal), "the document lacks: " + line);
            CoreAssert.Equal(2097152, RunnerProtocol.MaxMessageBytes, "message limit");
            CoreAssert.Equal("1048576 67108864 512 134217728 64", RunnerProtocol.MaxSuitePartBytes + " " + RunnerProtocol.MaxSuiteBytesPerRun + " " + RunnerProtocol.MaxSuiteFilesPerRun + " " + Waffle.Runner.Agent.RunnerSuiteParts.MaxBytes + " " + Waffle.Runner.Agent.RunnerSuiteParts.MaxRuns, "limits of suite files in parts");
            CoreAssert.Equal(2147483648L, new Waffle.Runner.Policy.RunnerPolicy().MaxSpoolBytes, "spool limit");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => t.DropDelay = TimeSpan.Zero, "zero");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => t.HeartbeatInterval = TimeSpan.FromDays(2), "two days");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => t.BusyHeartbeatInterval = TimeSpan.Zero, "zero while busy");
            return Task.CompletedTask;
        }

        private static void Refused(string? text, string what)
        {
            try
            {
                RunnerProtocol.Deserialize(text);
            }
            catch (RunnerProtocolException)
            {
                return;
            }
            throw new InvalidOperationException("Accepted: " + what);
        }

        private static int Mutate(JsonNode node, Func<string> whole)
        {
            int refused = 0;
            string[] values = new string[] { "null", "\"\"", "-1", "1e99", "9223372036854775808", "[]", "{}", "true", "[null]", "[[]]", "\"\\u0000\"", "\"" + new string('x', 70000) + "\"" };
            if (node is JsonObject obj)
            {
                foreach (string name in obj.Select(p => p.Key).ToList())
                {
                    JsonNode? before = obj[name]?.DeepClone();
                    foreach (string v in values)
                    {
                        obj[name] = JsonNode.Parse(v);
                        refused += Try(whole(), name + " = " + v.Substring(0, Math.Min(v.Length, 20)));
                    }
                    obj.Remove(name);
                    refused += Try(whole(), "without " + name);
                    obj[name] = before;
                    if (obj[name] != null) refused += Mutate(obj[name]!, whole);
                }
            }
            else if (node is JsonArray array)
            {
                for (int i = 0; i < array.Count; i++) if (array[i] != null) refused += Mutate(array[i]!, whole);
            }
            return refused;
        }

        private static int Try(string text, string what)
        {
            try
            {
                RunnerMessage message = RunnerProtocol.Deserialize(text);
                // Whatever is accepted can also be written.
                RunnerProtocol.Serialize(message);
                return 0;
            }
            catch (RunnerProtocolException)
            {
                return 1;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(what + " gave " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        private static Task MalformedAsync(CancellationToken ct)
        {
            foreach (string? text in new string?[] { null, "", " ", "x", "{", "[]", "1", "null", "{}", "{\"type\":1}", "{\"type\":null}", "{\"type\":\"nope\"}", "{\"type\":\"runCancel\"}", "{\"type\":\"runCancel\",\"runId\":\"a/b\",\"leaseEpoch\":1}", "{\"type\":\"runCancel\",\"runId\":\"a\",\"leaseEpoch\":0}", new string('[', 5000) })
                Refused(text, text ?? "null");
            RunnerProtocolException unknown = CoreAssert.Throws<RunnerProtocolException>(() => RunnerProtocol.Deserialize("{\"type\":\"nope\"}"), "unknown type");
            CoreAssert.Equal(RunnerErrorCodes.UnknownType, unknown.Code, "code");
            foreach (KeyValuePair<string, string> e in MessageExamples())
            {
                JsonNode root = JsonNode.Parse(e.Value)!;
                int refused = Mutate(root, () => root.ToJsonString());
                CoreAssert.True(refused > 10, e.Key + " refused only " + refused + " mutations");
            }
            return Task.CompletedTask;
        }

        private static Task OversizedAsync(CancellationToken ct)
        {
            string large = "{\"type\":\"runCancel\",\"runId\":\"a\",\"leaseEpoch\":1,\"x\":\"" + new string('\u00e9', 1048576) + "\"}";
            CoreAssert.Equal(RunnerErrorCodes.MessageTooLarge, CoreAssert.Throws<RunnerProtocolException>(() => RunnerProtocol.Deserialize(large), "reading").Code, "bytes count, not characters");
            RunnerTelemetryBatch batch = new RunnerTelemetryBatch { RunId = "a", LeaseEpoch = 1, Sequence = 1, DeliveryId = "a:1:1" };
            using (JsonDocument doc = JsonDocument.Parse("\"" + new string('x', 2097152) + "\"")) batch.Records.Add(new RunnerRecord { Attempt = 1, Sequence = 1, Kind = "trial", Data = doc.RootElement.Clone() });
            CoreAssert.Equal(RunnerErrorCodes.MessageTooLarge, CoreAssert.Throws<RunnerProtocolException>(() => RunnerProtocol.Serialize(batch), "writing").Code, "code");
            return Task.CompletedTask;
        }

        private static Task VersionsAsync(CancellationToken ct)
        {
            foreach (string v in new string[] { "1.0", "1.7", "1.99" }) CoreAssert.True(RunnerProtocol.IsCompatible("1.0", v), v + " is compatible");
            foreach (string? v in new string?[] { null, "", "2.0", "0.9", "1", "1.x", "11.0", "1.0.0", " 1.0", "-1.0" }) CoreAssert.True(!RunnerProtocol.IsCompatible("1.0", v), v + " is not compatible");
            return Task.CompletedTask;
        }

        private static Task UnknownFieldsAsync(CancellationToken ct)
        {
            RunnerRunCancel m = (RunnerRunCancel)RunnerProtocol.Deserialize("{\"future\":{\"a\":[1]},\"type\":\"runCancel\",\"runId\":\"a\",\"leaseEpoch\":1}");
            CoreAssert.Equal("a", m.RunId, "run");
            return Task.CompletedTask;
        }

        private static Task SettersAsync(CancellationToken ct)
        {
            CoreAssert.Throws<ArgumentNullException>(() => new RunnerRunOffer { Subject = null! }, "null subject");
            CoreAssert.Throws<ArgumentNullException>(() => new RunnerRunOffer { Packs = null! }, "null list");
            CoreAssert.Throws<ArgumentException>(() => new RunnerRunOffer { RunId = "../x" }, "a path as run id");
            CoreAssert.Throws<ArgumentException>(() => new RunnerRunOffer { Group = "../x" }, "a path as group");
            CoreAssert.Throws<ArgumentException>(() => new RunnerRunOffer { Group = "" }, "an empty group");
            CoreAssert.True(new RunnerRunOffer().Group == null, "no group unless the server says one");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RunnerRunOffer { LeaseEpoch = 0 }, "epoch 0");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RunnerRunSettings { Trials = 0 }, "no trials");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RunnerRunSettings { Temperature = Double.NaN }, "NaN");
            CoreAssert.Throws<ArgumentException>(() => new RunnerSubject { ApiKeyRef = "OPENAI_API_KEY" }, "a reference without env:");
            CoreAssert.Throws<ArgumentException>(() => new RunnerPackRef { Sha256 = new string('A', 64) }, "upper case hash");
            CoreAssert.Throws<ArgumentException>(() => new RunnerHeader { Name = "X Y" }, "header name");
            CoreAssert.Throws<ArgumentException>(() => new RunnerHeader { Value = "a\r\nHost: b" }, "header injection");
            CoreAssert.Throws<ArgumentException>(() => new RunnerRunCancel { TraceParent = "00-x" }, "trace parent");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RunnerRunInstruction { Action = (RunnerInstructionEnum)9 }, "enum");
            ArgumentException secret = CoreAssert.Throws<ArgumentException>(() => new RunnerHeader { Value = "top-secret\n" }, "header value");
            CoreAssert.True(!secret.Message.Contains("top-secret", StringComparison.Ordinal), "a message repeats a secret");
            RunnerHeartbeat h = new RunnerHeartbeat { SpoolBytes = -5, RoundTripMs = Double.NaN, Reconnects = -1 };
            CoreAssert.Equal("0  0", h.SpoolBytes + " " + h.RoundTripMs + " " + h.Reconnects, "measurements are clamped");
            return Task.CompletedTask;
        }

        private static RunnerRecord Record(string json)
        {
            using (JsonDocument doc = JsonDocument.Parse(json)) return new RunnerRecord { Attempt = 2, Sequence = 9, Kind = "trial", Data = doc.RootElement.Clone() };
        }

        private static RunnerRecord Part(long sequence, int index, int count, int size)
        {
            return new RunnerRecord { Attempt = 1, Sequence = sequence, Kind = "trial", Chunk = new RunnerRecordChunk { Index = index, Count = count, Content = new string('A', size) } };
        }

        private static Task AssemblerLimitAsync(CancellationToken ct)
        {
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RunnerRecordAssembler(1024, 1023), "limit");
            RunnerRecordAssembler a = new RunnerRecordAssembler(1024 * 1024, 10000);
            CoreAssert.True(a.Add(Part(1, 0, 2, 4000)) == null && a.Add(Part(2, 0, 2, 4000)) == null, "two wait");
            CoreAssert.Equal(RunnerErrorCodes.MessageTooLarge, CoreAssert.Throws<RunnerProtocolException>(() => a.Add(Part(3, 0, 2, 4000)), "a third is too much").Code, "code");
            CoreAssert.Equal(2, a.Pending, "it is not kept");
            // The same part again takes no more room.
            for (int i = 0; i < 10; i++) a.Add(Part(1, 0, 2, 4000));
            CoreAssert.Equal(RunnerErrorCodes.InvalidMessage, CoreAssert.Throws<RunnerProtocolException>(() => a.Add(Part(1, 0, 3, 10)), "another count").Code, "code");
            CoreAssert.Equal(1, a.Pending, "a record that contradicts itself is forgotten");
            CoreAssert.True(a.Add(Part(4, 0, 2, 4000)) == null, "its room is free again");
            CoreAssert.Equal(RunnerErrorCodes.MessageTooLarge, CoreAssert.Throws<RunnerProtocolException>(() => a.Add(Part(5, 0, 100000, 1)), "places alone take room").Code, "code");
            RunnerRecordAssembler many = new RunnerRecordAssembler(1024 * 1024, 10000);
            string json = "{\"text\":\"" + String.Concat(Enumerable.Range(0, 1500).Select(i => (char)('a' + i * 7919 % 26))) + "\"}";
            for (int i = 0; i < 100; i++)
            {
                RunnerRecord? whole = null;
                RunnerRecord record = new RunnerRecord { Attempt = 1, Sequence = i + 1, Kind = "trial", Data = JsonDocument.Parse(json).RootElement.Clone() };
                foreach (RunnerRecord part in RunnerRecordAssembler.Split(record, 1024)) whole = many.Add(part);
                CoreAssert.Equal(json, whole!.Data!.Value.GetRawText(), "record " + i);
            }
            return Task.CompletedTask;
        }

        private static Task AssemblerAsync(CancellationToken ct)
        {
            StringBuilder text = new StringBuilder("\"");
            for (int i = 0; i < 20000; i++) text.Append(Waffle.Hashing.Fnv1a.Hex64(i.ToString(CultureInfo.InvariantCulture)));
            string json = text.Append('"').ToString();
            List<RunnerRecord> parts = RunnerRecordAssembler.Split(Record(json), 4096);
            CoreAssert.True(parts.Count > 20, "parts: " + parts.Count);
            CoreAssert.Equal(1, RunnerRecordAssembler.Split(Record("\"small\""), 4096).Count, "a small record stays whole");
            parts.Reverse();
            RunnerRecordAssembler joined = new RunnerRecordAssembler();
            CoreAssert.True(joined.Add(parts[0]) == null && joined.Add(parts[0]) == null, "a repeated part does not finish it");
            CoreAssert.Equal(1, joined.Pending, "pending");
            RunnerRecord? whole = null;
            foreach (RunnerRecord p in parts.Skip(1)) whole = joined.Add(p);
            CoreAssert.Equal(json, whole!.Data!.Value.GetRawText(), "content");
            CoreAssert.Equal("2 9 trial 0", whole.Attempt + " " + whole.Sequence + " " + whole.Kind + " " + joined.Pending, "identity");

            RunnerRecordAssembler small = new RunnerRecordAssembler(1024);
            RunnerProtocolException bomb = CoreAssert.Throws<RunnerProtocolException>(() => { foreach (RunnerRecord p in RunnerRecordAssembler.Split(Record("\"" + new string('a', 5000000) + "\""), 4096)) small.Add(p); }, "a record that expands too far");
            CoreAssert.Equal(RunnerErrorCodes.MessageTooLarge, bomb.Code, "code");
            RunnerRecord bad = new RunnerRecord { Attempt = 1, Sequence = 1, Kind = "trial", Chunk = new RunnerRecordChunk { Index = 0, Count = 1, Content = "bm90IGd6aXA=" } };
            CoreAssert.Equal(RunnerErrorCodes.InvalidMessage, CoreAssert.Throws<RunnerProtocolException>(() => new RunnerRecordAssembler().Add(bad), "not gzip").Code, "code");
            RunnerRecordAssembler mixed = new RunnerRecordAssembler();
            mixed.Add(new RunnerRecord { Attempt = 1, Sequence = 1, Kind = "trial", Chunk = new RunnerRecordChunk { Index = 0, Count = 2, Content = "aa" } });
            CoreAssert.Throws<RunnerProtocolException>(() => mixed.Add(new RunnerRecord { Attempt = 1, Sequence = 1, Kind = "trial", Chunk = new RunnerRecordChunk { Index = 1, Count = 3, Content = "aa" } }), "different counts");
            return Task.CompletedTask;
        }
    }
}
