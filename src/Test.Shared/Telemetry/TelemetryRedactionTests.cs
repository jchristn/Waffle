namespace Test.Shared.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Telemetry;

    /// <summary>
    /// A canary key never reaches a sink or the disk, whatever form it takes.
    /// </summary>
    public static class TelemetryRedactionTests
    {
        private const string _Suite = "Telemetry-Redaction";
        private const string _Key = "sk-canary/7Qx+9\"Zv&1234567890";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Telemetry redaction", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Forms", "Plain, escaped, encoded and truncated keys are replaced", ct => { Forms(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "Kept", "Other text is not changed", ct => { Kept(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "Split", "A key split across texts at any point is replaced", ct => { Split(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "EveryField", "A key in any text field of any record is replaced before the sink", EveryFieldAsync),
                new TestCaseDescriptor(_Suite, "SplitFields", "A key split across two fields or list entries is replaced", SplitFieldsAsync),
                new TestCaseDescriptor(_Suite, "WholeRun", "A key in answers, bodies and output of a run is in no sink, file or spool", WholeRunAsync),
                new TestCaseDescriptor(_Suite, "Warnings", "A key in a sink's error is not in the warnings", WarningsAsync),
                new TestCaseDescriptor(_Suite, "HashAfter", "Sizes and hashes are taken after redaction", HashAfterAsync),
                new TestCaseDescriptor(_Suite, "Short", "Very short secrets are ignored", ct => { Short(); return Task.CompletedTask; })
            });
        }

        private static void Forms()
        {
            TelemetryRedactor r = new TelemetryRedactor(new string?[] { _Key, null, "" });
            string json = JsonSerializer.Serialize(_Key, TelemetryJsonContext.Default.String);
            string twice = JsonSerializer.Serialize(json, TelemetryJsonContext.Default.String);
            Dictionary<string, string> forms = new Dictionary<string, string>
            {
                { "plain", _Key },
                { "json", json },
                { "json in json", twice },
                { "relaxed json", _Key.Replace("\"", "\\\"") },
                { "slashes", _Key.Replace("/", "\\/").Replace("\"", "\\\"") },
                { "url", Uri.EscapeDataString(_Key) },
                { "url twice", Uri.EscapeDataString(Uri.EscapeDataString(_Key)) },
                { "cut", _Key.Substring(0, _Key.Length - 5) }
            };
            foreach (KeyValuePair<string, string> f in forms)
            {
                string text = r.Redact("before " + f.Value + " after");
                CoreAssert.True(text.StartsWith("before ", StringComparison.Ordinal) && text.EndsWith(" after", StringComparison.Ordinal), f.Key + " changed the text around it: " + text);
                CoreAssert.True(!text.Contains("canary", StringComparison.Ordinal) && !text.Contains("9\\", StringComparison.Ordinal) && !text.Contains("Zv", StringComparison.Ordinal), f.Key + " was found in: " + text);
            }
            for (int pad = 0; pad < 6; pad++)
            {
                string encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(new string('u', pad) + ":" + _Key + new string('z', pad)));
                foreach (string e in new string[] { encoded, encoded.Replace('+', '-').Replace('/', '_') })
                {
                    string text = r.Redact("Basic " + e);
                    CoreAssert.True(!text.Contains(e.Substring(8, 20), StringComparison.Ordinal), "Base64 at offset " + pad + " was not found: " + text);
                }
            }
        }

        private static void Kept()
        {
            TelemetryRedactor r = new TelemetryRedactor(new string?[] { _Key });
            foreach (string s in new string[] { "", "sk-", "sk-can", "a normal text with 100% \\u0041 escapes \\ and %zz", "7890 apples", "C:\\new\\table" })
                CoreAssert.Equal(s, r.Redact(s), "text without a key");
            CoreAssert.Equal("", r.Redact((string?)null), "null");
            CoreAssert.True(!new TelemetryRedactor(null).Active, "active without secrets");
            CoreAssert.Equal(_Key, new TelemetryRedactor(null).Redact(_Key), "text without secrets");
        }

        private static void Split()
        {
            TelemetryRedactor r = new TelemetryRedactor(new string?[] { _Key });
            for (int at = 1; at < _Key.Length; at++)
            {
                List<string?> two = new List<string?> { "a " + _Key.Substring(0, at), _Key.Substring(at) + " b" };
                r.Redact(two);
                Gone(String.Concat(two), "split at " + at);
                CoreAssert.True(two[0]!.StartsWith("a ", StringComparison.Ordinal) && two[1]!.EndsWith(" b", StringComparison.Ordinal), "text around the key was lost");
            }
            List<string?> letters = _Key.Select(c => (string?)c.ToString()).ToList();
            letters.Insert(3, null);
            r.Redact(letters);
            Gone(String.Concat(letters), "one letter each");
            CoreAssert.Equal(_Key.Length + 1, letters.Count, "number of texts");
            CoreAssert.Throws<ArgumentNullException>(() => r.Redact((IList<string?>)null!), "null list");
        }

        private static async Task EveryFieldAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            int fields = 0;
            await using (TelemetryRecorder recorder = new TelemetryRecorder("r", new TelemetryOptions { Level = TelemetryLevelEnum.Full, SecretValues = new List<string> { _Key } }, sink))
            {
                foreach (TelemetryRecordKindEnum kind in Enum.GetValues<TelemetryRecordKindEnum>())
                {
                    if (kind == TelemetryRecordKindEnum.Run) continue;
                    TelemetryRecord record = TelemetryCatalogTests.Filled(kind);
                    foreach (TelemetryField f in TelemetryCatalog.Fields(kind))
                    {
                        object? v = TelemetryAccess.Get(record, f.Name);
                        if (f.AllowedValues.Count > 0) continue;
                        System.Text.Json.Serialization.Metadata.JsonPropertyInfo p = TelemetryJsonContext.Default.GetTypeInfo(record.GetType())!.Properties.Single(x => x.Name == f.Name);
                        if (v is string) p.Set!(record, "x " + _Key);
                        else if (v is List<string>) p.Set!(record, new List<string> { _Key, "ok" });
                        else if (v is Dictionary<string, string>) p.Set!(record, new Dictionary<string, string> { { "a", _Key }, { _Key, "b" } });
                        else if (v is Dictionary<string, double>) p.Set!(record, new Dictionary<string, double> { { _Key, 1 } });
                        else continue;
                        fields++;
                    }
                    record.CaseId = "case " + _Key;
                    recorder.Run.Write(record);
                }
                recorder.Run.Record.CommandLine = "--key " + _Key;
            }
            CoreAssert.True(fields > 80, "only " + fields + " fields were tried");
            foreach (TelemetryRecord r in sink.Records()) Gone(TelemetryJson.ToText(r), r.Kind.ToString());
        }

        private static async Task SplitFieldsAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            await using (TelemetryRecorder recorder = new TelemetryRecorder("r", new TelemetryOptions { Level = TelemetryLevelEnum.Full, SecretValues = new List<string> { _Key } }, sink))
            {
                recorder.Run.Write(new WorkspaceCommandTelemetry { Arguments = new List<string> { "-k", _Key.Substring(0, 11), _Key.Substring(11) }, Stdout = "out " + _Key.Substring(0, 9), Stderr = _Key.Substring(9) });
            }
            WorkspaceCommandTelemetry c = TelemetryAssert.Final<WorkspaceCommandTelemetry>(sink.Records()).Single();
            Gone(String.Concat(c.Arguments!), "arguments");
            Gone(c.Stdout + c.Stderr, "output");
            CoreAssert.True(c.Arguments!.Count == 3 && c.Arguments[0] == "-k", "arguments");
        }

        private static async Task WholeRunAsync(CancellationToken token)
        {
            await TelemetryAssert.InFolderAsync(async folder =>
            {
                string path = Path.Combine(folder, "a.trace.jsonl");
                List<string> disk = new List<string>();
                ScriptedSink slow = new ScriptedSink(async (call, ct) =>
                {
                    if (call < 3) await Task.Delay(50, ct).ConfigureAwait(false);
                    foreach (string f in Directory.GetFiles(folder, "waffle-spool-*"))
                        using (FileStream s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                        using (StreamReader r = new StreamReader(s)) disk.Add(await r.ReadToEndAsync(ct).ConfigureAwait(false));
                });
                TelemetryOptions options = new TelemetryOptions { Level = TelemetryLevelEnum.Full, SecretValues = new List<string> { _Key }, MaxQueuedContentBytes = 200000, QueueCapacity = 5000, BatchSize = 10, FlushIntervalMs = 0, SpoolDirectory = folder };
                TelemetryStatus status = await TelemetryScript.RunAsync(options, new FanOutTelemetrySink(new ITelemetrySink[] { slow, new JsonLinesTelemetrySink(path) }), 10, 4, "{\"auth\":" + JsonSerializer.Serialize("Bearer " + _Key, TelemetryJsonContext.Default.String) + "}").ConfigureAwait(false);
                CoreAssert.True(status.TelemetryComplete, String.Join("; ", status.Warnings));
                foreach (TelemetryRecord r in slow.Records()) Gone(TelemetryJson.ToText(r), r.Id);
                foreach (TelemetryRecord r in await TelemetryAssert.ReadAsync(path, true, token).ConfigureAwait(false)) Gone(TelemetryJson.ToText(r), "file " + r.Id);
                CoreAssert.True(TelemetryAssert.Final<AttemptTelemetry>(slow.Records()).All(a => a.ResponseBody!.Contains("Bearer ***", StringComparison.Ordinal)), "the rest of a body was lost");
                foreach (string text in disk) Gone(text, "spool");
            }).ConfigureAwait(false);
        }

        private static async Task WarningsAsync(CancellationToken token)
        {
            ScriptedSink sink = new ScriptedSink((call, ct) => throw new IOException("refused " + _Key));
            TelemetryStatus status = await TelemetryScript.RunAsync(new TelemetryOptions { SinkRetries = 0, SecretValues = new List<string> { _Key } }, sink).ConfigureAwait(false);
            CoreAssert.True(status.Warnings.Any(w => w.Contains("refused", StringComparison.Ordinal)), "no warning");
            foreach (string w in status.Warnings) Gone(w, "warning");
        }

        private static async Task HashAfterAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            await using (TelemetryRecorder recorder = new TelemetryRecorder("r", new TelemetryOptions { CaptureContent = false, SecretValues = new List<string> { _Key } }, sink))
                recorder.Run.Write(new TurnTelemetry { FinalText = _Key });
            TelemetryContent c = TelemetryAssert.Final<TurnTelemetry>(sink.Records()).Single().Content!["finalText"];
            CoreAssert.True(c.Bytes == 3 && c.Sha256 == Convert.ToHexString(System.Security.Cryptography.SHA256.HashData("***"u8)).ToLowerInvariant(), "the hash of the key could be used to test guesses");
        }

        private static void Short()
        {
            TelemetryRedactor r = new TelemetryRedactor(new string?[] { "abc", "a1b2" });
            CoreAssert.Equal("abc", r.Redact("abc"), "three characters");
            CoreAssert.Equal("x *** y", r.Redact("x a1b2 y"), "four characters");
        }

        private static void Gone(string text, string where)
        {
            string plain = text.Replace("\\\\", "\\").Replace("\\\"", "\"");
            foreach (string piece in new string[] { "canary", "7Qx+9", "Zv&12" })
                CoreAssert.True(!plain.Contains(piece, StringComparison.Ordinal), "part of the key is in " + where + ": " + (text.Length > 300 ? text.Substring(0, 300) : text));
        }
    }
}
