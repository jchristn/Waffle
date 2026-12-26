namespace Test.Shared.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Telemetry;

    /// <summary>
    /// Sinks that are slow, broken or stuck, a full spool, and trace files that a crash cut short.
    /// </summary>
    public static class TelemetryDeliveryTests
    {
        private const string _Suite = "Telemetry-Delivery";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Telemetry delivery", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "SlowSink", "A slow sink does not slow the run, and everything arrives in order through the disk", SlowSinkAsync),
                new TestCaseDescriptor(_Suite, "FullSpool", "A full spool drops content before records and counts both", FullSpoolAsync),
                new TestCaseDescriptor(_Suite, "TinySpool", "When not even records fit, they are counted as lost", TinySpoolAsync),
                new TestCaseDescriptor(_Suite, "NoSpool", "With the spool off, memory limits apply and content goes first", NoSpoolAsync),
                new TestCaseDescriptor(_Suite, "BrokenSpool", "A spool folder that cannot be used adds a warning", BrokenSpoolAsync),
                new TestCaseDescriptor(_Suite, "FlakySink", "A sink that fails sometimes loses nothing", FlakySinkAsync),
                new TestCaseDescriptor(_Suite, "FailingSink", "A sink that always fails adds warnings and never throws", FailingSinkAsync),
                new TestCaseDescriptor(_Suite, "ThrowingSink", "A sink that throws before it returns a task is handled the same", ThrowingSinkAsync),
                new TestCaseDescriptor(_Suite, "StuckSink", "A sink that never returns does not hold up the end of the run", StuckSinkAsync),
                new TestCaseDescriptor(_Suite, "CancelDrain", "Canceling the wait returns at once with counts", CancelDrainAsync),
                new TestCaseDescriptor(_Suite, "Complete", "Completing twice gives the same result, also after disposing", CompleteAsync),
                new TestCaseDescriptor(_Suite, "FullMemorySink", "A memory sink with a limit reports what it refused", FullMemorySinkAsync),
                new TestCaseDescriptor(_Suite, "FanOut", "Every sink gets every record once, also when one fails", FanOutAsync),
                new TestCaseDescriptor(_Suite, "FanOutInput", "Fan out refuses null and no sinks", FanOutInputAsync),
                new TestCaseDescriptor(_Suite, "File", "A trace file holds what a memory sink got", FileAsync),
                new TestCaseDescriptor(_Suite, "FileRetry", "A batch whose write failed is not in the file twice", FileRetryAsync),
                new TestCaseDescriptor(_Suite, "CrashReread", "A file cut at any point can be read up to there", CrashRereadAsync),
                new TestCaseDescriptor(_Suite, "CrashMidRun", "A run that never ends leaves a readable trace with interrupted work", CrashMidRunAsync),
                new TestCaseDescriptor(_Suite, "Append", "A resumed run adds to a damaged file", AppendAsync),
                new TestCaseDescriptor(_Suite, "Reader", "Plain files, damaged lines, unknown kinds and empty files", ReaderAsync),
                new TestCaseDescriptor(_Suite, "Paths", "Names of trace files", ct => { Paths(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "Validator", "The trace check finds each kind of damage", ct => { Validator(); return Task.CompletedTask; })
            });
        }

        private static async Task SlowSinkAsync(CancellationToken token)
        {
            await TelemetryAssert.InFolderAsync(async folder =>
            {
                TaskCompletionSource open = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                ScriptedSink sink = new ScriptedSink((call, ct) => open.Task);
                TelemetryOptions options = new TelemetryOptions { Level = TelemetryLevelEnum.Full, QueueCapacity = 50000, MaxQueuedContentBytes = 400000, BatchSize = 64, FlushIntervalMs = 0, SpoolDirectory = folder };
                TelemetryRecorder recorder = new TelemetryRecorder("r", options, sink);
                Stopwatch sw = Stopwatch.StartNew();
                string text = new string('x', 1000);
                for (int i = 0; i < 12000; i++) recorder.Run.Write(new EventTelemetry { EventType = TelemetryEventEnum.Warning, Message = i.ToString() });
                double ms = sw.Elapsed.TotalMilliseconds;
                // At most 10000 records wait in memory, so from here on everything goes to the disk. Content is dropped when it comes
                // faster than the disk takes it, so the content below waits for the disk:
                // at most 100 records are behind when the next 50 come, and 200 of 2000 bytes fit.
                Func<bool> onDisk = () => recorder.Status().Recorded - recorder.Status().SpooledRecords <= 10100;
                await UntilAsync(onDisk, token).ConfigureAwait(false);
                using (TelemetryScope<HarnessTelemetry> harness = recorder.Run.Begin(new RequestTelemetry()).Begin(new HarnessTelemetry()))
                {
                    for (int i = 0; i < 400; i++)
                    {
                        harness.Write(new HarnessEventTelemetry { Index = i, Body = text });
                        if (i % 50 == 0) await UntilAsync(onDisk, token).ConfigureAwait(false);
                    }
                    harness.End();
                    harness.Parent!.End();
                }
                CoreAssert.True(ms < 2000, "recording took " + ms + " ms while the sink was blocked");
                await UntilAsync(() => recorder.Status().SpooledRecords > 0, token).ConfigureAwait(false);
                string[] files = Directory.GetFiles(folder);
                CoreAssert.True(files.Length > 0, "nothing was written to the spool folder");
                if (!OperatingSystem.IsWindows()) CoreAssert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(files[0]), "mode of a spool file");
                open.SetResult();
                recorder.Run.End();
                TelemetryStatus status = await recorder.CompleteAsync(CancellationToken.None).ConfigureAwait(false);
                CoreAssert.True(status.TelemetryComplete && status.PeakSpoolBytes > 0, "not complete: " + String.Join("; ", status.Warnings));
                List<TelemetryRecord> records = sink.Records();
                CoreAssert.Equal(12406, records.Count, "records");
                for (int i = 0; i < records.Count; i++) CoreAssert.Equal((long)i + 1, records[i].Sequence, "order");
                CoreAssert.True(records.OfType<HarnessEventTelemetry>().All(h => h.Body == text), "content was lost on the way through the disk");
                CoreAssert.Equal(0, Directory.GetFiles(folder).Length, "spool files left behind");
            }).ConfigureAwait(false);
        }

        private static async Task FullSpoolAsync(CancellationToken token)
        {
            await TelemetryAssert.InFolderAsync(async folder =>
            {
                TaskCompletionSource open = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                ScriptedSink sink = new ScriptedSink((call, ct) => open.Task);
                TelemetryOptions options = new TelemetryOptions { Level = TelemetryLevelEnum.Full, MaxQueuedContentBytes = 3000000, QueueCapacity = 2000, BatchSize = 1, FlushIntervalMs = 0, MaxSpoolBytes = 1000000, SpoolDirectory = folder };
                TelemetryRecorder recorder = new TelemetryRecorder("r", options, sink);
                string text = new string('x', 20000);
                for (int i = 0; i < 100; i++) recorder.Run.Write(new HarnessEventTelemetry { Index = i, Body = text });
                await UntilAsync(() => recorder.Status().PeakSpoolBytes >= 0 && sink.Calls == 1, token).ConfigureAwait(false);
                for (int i = 100; i < 260; i++)
                {
                    recorder.Run.Write(new HarnessEventTelemetry { Index = i, Body = text });
                    if (i % 20 == 0) await Task.Delay(10, token).ConfigureAwait(false);
                }
                await UntilAsync(() => recorder.Status().DroppedContent > 0, token).ConfigureAwait(false);
                open.SetResult();
                recorder.Run.End();
                TelemetryStatus status = await recorder.CompleteAsync(CancellationToken.None).ConfigureAwait(false);
                CoreAssert.True(!status.TelemetryComplete, "the run counts as complete");
                CoreAssert.Equal(0L, status.DroppedRecords, "records lost while content could still be dropped");
                CoreAssert.True(status.PeakSpoolBytes <= 1000000, "the spool grew to " + status.PeakSpoolBytes);
                List<HarnessEventTelemetry> events = sink.Records().OfType<HarnessEventTelemetry>().ToList();
                CoreAssert.Equal(260, events.Count, "events");
                CoreAssert.Equal(status.DroppedContent, (long)events.Count(e => e.Body == null && e.Missing!["body"] == TelemetryMissingEnum.Dropped), "events without content");
                RunTelemetry run = TelemetryAssert.Final<RunTelemetry>(sink.Records()).Single();
                CoreAssert.True(run.TelemetryComplete == false && run.DroppedContent == status.DroppedContent && run.DroppedRecords == 0, "the run record does not say what was lost");
                CoreAssert.True(status.Warnings.Any(w => w.Contains("incomplete", StringComparison.Ordinal)), "no warning");
            }).ConfigureAwait(false);
        }

        private static async Task TinySpoolAsync(CancellationToken token)
        {
            await TelemetryAssert.InFolderAsync(async folder =>
            {
                TaskCompletionSource open = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                ScriptedSink sink = new ScriptedSink((call, ct) => open.Task);
                TelemetryRecorder recorder = new TelemetryRecorder("r", new TelemetryOptions { QueueCapacity = 1000, BatchSize = 1, FlushIntervalMs = 0, MaxSpoolBytes = 2000, SpoolDirectory = folder }, sink);
                for (int i = 0; i < 3000; i++)
                {
                    recorder.Run.Event(TelemetryEventEnum.Warning, "w");
                    if (i % 500 == 0) await Task.Delay(20, token).ConfigureAwait(false);
                }
                open.SetResult();
                recorder.Run.End();
                TelemetryStatus status = await recorder.CompleteAsync(CancellationToken.None).ConfigureAwait(false);
                CoreAssert.True(status.DroppedRecords > 0 && !status.TelemetryComplete, "nothing was lost");
                CoreAssert.Equal(status.Recorded - status.DroppedRecords, (long)sink.Records().Count, "counts");
                CoreAssert.Equal(status.DroppedRecords, TelemetryAssert.Final<RunTelemetry>(sink.Records()).Single().DroppedRecords, "count on the run record");
            }).ConfigureAwait(false);
        }

        private static async Task NoSpoolAsync(CancellationToken token)
        {
            TaskCompletionSource open = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            ScriptedSink sink = new ScriptedSink((call, ct) => open.Task);
            TelemetryRecorder recorder = new TelemetryRecorder("r", new TelemetryOptions { Level = TelemetryLevelEnum.Full, MaxSpoolBytes = 0, MaxQueuedContentBytes = 5000 }, sink);
            for (int i = 0; i < 50; i++) recorder.Run.Write(new HarnessEventTelemetry { Index = i, Body = new string('x', 1000) });
            await Task.Delay(50, token).ConfigureAwait(false);
            open.SetResult();
            recorder.Run.End();
            TelemetryStatus status = await recorder.CompleteAsync(CancellationToken.None).ConfigureAwait(false);
            CoreAssert.True(status.DroppedRecords == 0 && status.DroppedContent > 0 && status.SpooledRecords == 0, "lost " + status.DroppedRecords + " and " + status.DroppedContent);
        }

        private static async Task BrokenSpoolAsync(CancellationToken token)
        {
            await TelemetryAssert.InFolderAsync(async folder =>
            {
                string file = Path.Combine(folder, "file");
                await File.WriteAllTextAsync(file, "", token).ConfigureAwait(false);
                TaskCompletionSource open = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                ScriptedSink sink = new ScriptedSink((call, ct) => open.Task);
                TelemetryRecorder recorder = new TelemetryRecorder("r", new TelemetryOptions { Level = TelemetryLevelEnum.Full, MaxQueuedContentBytes = 3000, SpoolDirectory = Path.Combine(file, "below") }, sink);
                for (int i = 0; i < 30; i++)
                {
                    recorder.Run.Write(new HarnessEventTelemetry { Index = i, Body = new string('x', 1000) });
                    await Task.Delay(2, token).ConfigureAwait(false);
                }
                open.SetResult();
                recorder.Run.End();
                TelemetryStatus status = await recorder.CompleteAsync(CancellationToken.None).ConfigureAwait(false);
                CoreAssert.True(status.Warnings.Any(w => w.Contains("on disk", StringComparison.Ordinal)), "no warning: " + String.Join("; ", status.Warnings));
                CoreAssert.True(!status.TelemetryComplete && status.DroppedRecords <= 1, "lost " + status.DroppedRecords + " records");
            }).ConfigureAwait(false);
        }

        private static async Task FlakySinkAsync(CancellationToken token)
        {
            ScriptedSink sink = new ScriptedSink((call, ct) => call % 3 != 2 ? throw new IOException("busy disk") : Task.CompletedTask);
            TelemetryStatus status = await TelemetryScript.RunAsync(new TelemetryOptions { SinkRetryDelayMs = 1, BatchSize = 50 }, sink).ConfigureAwait(false);
            CoreAssert.True(status.TelemetryComplete && status.SinkFailures > 0 && status.Warnings.Count == 1, "complete " + status.TelemetryComplete + ", failures " + status.SinkFailures + ", warnings " + String.Join("; ", status.Warnings));
            TelemetryAssert.Tree(sink.Records());
        }

        private static async Task FailingSinkAsync(CancellationToken token)
        {
            ScriptedSink sink = new ScriptedSink((call, ct) => Task.FromException(new InvalidOperationException("no storage")));
            TelemetryStatus status = await TelemetryScript.RunAsync(new TelemetryOptions { SinkRetries = 1, SinkRetryDelayMs = 0 }, sink).ConfigureAwait(false);
            CoreAssert.True(!status.TelemetryComplete && status.Delivered == 0 && status.DroppedRecords == status.Recorded && status.SinkFailures >= 2, "status");
            CoreAssert.True(status.Warnings.Count == 2 && status.Warnings[0].Contains("no storage", StringComparison.Ordinal), "warnings: " + String.Join("; ", status.Warnings));
        }

        private static async Task ThrowingSinkAsync(CancellationToken token)
        {
            ScriptedSink sink = new ScriptedSink((call, ct) => throw new OperationCanceledException("a sink's own"));
            TelemetryStatus status = await TelemetryScript.RunAsync(new TelemetryOptions { SinkRetries = 0 }, sink).ConfigureAwait(false);
            CoreAssert.True(!status.TelemetryComplete && status.SinkFailures > 0, "a cancellation by the sink was not counted as a failure");
        }

        private static async Task StuckSinkAsync(CancellationToken token)
        {
            TaskCompletionSource never = new TaskCompletionSource();
            ScriptedSink sink = new ScriptedSink((call, ct) => never.Task);
            Stopwatch sw = Stopwatch.StartNew();
            TelemetryStatus status = await TelemetryScript.RunAsync(new TelemetryOptions { DrainTimeoutSeconds = 1 }, sink).ConfigureAwait(false);
            CoreAssert.True(sw.Elapsed.TotalSeconds < 20, "the end took " + sw.Elapsed.TotalSeconds + " s");
            CoreAssert.True(!status.TelemetryComplete && status.DroppedRecords == status.Recorded && status.Warnings.Count >= 2, "status");
        }

        private static async Task CancelDrainAsync(CancellationToken token)
        {
            ScriptedSink sink = new ScriptedSink((call, ct) => Task.Delay(Timeout.Infinite, ct));
            TelemetryRecorder recorder = new TelemetryRecorder("r", new TelemetryOptions { DrainTimeoutSeconds = 600 }, sink);
            recorder.Run.Event(TelemetryEventEnum.Pause, "p");
            using (CancellationTokenSource stop = new CancellationTokenSource(100))
            {
                Stopwatch sw = Stopwatch.StartNew();
                TelemetryStatus status = await recorder.CompleteAsync(stop.Token).ConfigureAwait(false);
                CoreAssert.True(sw.Elapsed.TotalSeconds < 10 && !status.TelemetryComplete && status.DroppedRecords > 0, "took " + sw.Elapsed);
            }
        }

        private static async Task CompleteAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            TelemetryRecorder recorder = new TelemetryRecorder("r", null, sink);
            TelemetryStatus a = await recorder.CompleteAsync(CancellationToken.None).ConfigureAwait(false);
            TelemetryStatus b = await recorder.CompleteAsync(CancellationToken.None).ConfigureAwait(false);
            await recorder.DisposeAsync().ConfigureAwait(false);
            CoreAssert.True(ReferenceEquals(a, b) && a.TelemetryComplete, "results");
            CoreAssert.Equal(TelemetryStatusEnum.Canceled, sink.Records().Single().Status, "a run that was not ended");
        }

        private static async Task FullMemorySinkAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink(10);
            TelemetryStatus status = await TelemetryScript.RunAsync(new TelemetryOptions { SinkRetries = 0, BatchSize = 5 }, sink).ConfigureAwait(false);
            CoreAssert.True(status.Delivered > 0 && status.Delivered <= 10 && status.Delivered == sink.Records().Count && status.DroppedRecords == status.Recorded - status.Delivered && !status.TelemetryComplete, "delivered " + status.Delivered);
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new MemoryTelemetrySink(0), "limit 0");
        }

        private static async Task FanOutAsync(CancellationToken token)
        {
            MemoryTelemetrySink good = new MemoryTelemetrySink();
            ScriptedSink flaky = new ScriptedSink((call, ct) => call % 2 == 0 ? throw new IOException("flaky") : Task.CompletedTask);
            TelemetryStatus status = await TelemetryScript.RunAsync(new TelemetryOptions { SinkRetryDelayMs = 0, BatchSize = 20 }, new FanOutTelemetrySink(new ITelemetrySink[] { good, flaky })).ConfigureAwait(false);
            CoreAssert.True(status.TelemetryComplete && status.SinkFailures > 0, "status");
            TelemetryAssert.Tree(good.Records());
            CoreAssert.True(good.Records().Select(r => r.Sequence).SequenceEqual(flaky.Records().Select(r => r.Sequence)), "the sinks differ");

            good = new MemoryTelemetrySink();
            ScriptedSink dead = new ScriptedSink((call, ct) => throw new IOException("dead"));
            status = await TelemetryScript.RunAsync(new TelemetryOptions { SinkRetries = 1, SinkRetryDelayMs = 0 }, new FanOutTelemetrySink(new ITelemetrySink[] { dead, good })).ConfigureAwait(false);
            CoreAssert.True(!status.TelemetryComplete && good.Completed, "status with a dead sink");
            TelemetryAssert.Tree(good.Records());
        }

        private static Task FanOutInputAsync(CancellationToken token)
        {
            CoreAssert.Throws<ArgumentNullException>(() => new FanOutTelemetrySink(null!), "null");
            CoreAssert.Throws<ArgumentException>(() => new FanOutTelemetrySink(new List<ITelemetrySink>()), "none");
            CoreAssert.Throws<ArgumentException>(() => new FanOutTelemetrySink(new ITelemetrySink[] { null! }), "a null sink");
            return Task.CompletedTask;
        }

        private static async Task FileAsync(CancellationToken token)
        {
            await TelemetryAssert.InFolderAsync(async folder =>
            {
                string path = Path.Combine(folder, "new", "run.trace.jsonl.gz");
                MemoryTelemetrySink memory = new MemoryTelemetrySink();
                TelemetryStatus status = await TelemetryScript.RunAsync(new TelemetryOptions { Level = TelemetryLevelEnum.Full, BatchSize = 40 }, new FanOutTelemetrySink(new ITelemetrySink[] { memory, new JsonLinesTelemetrySink(path) }), 5, 3).ConfigureAwait(false);
                CoreAssert.True(status.TelemetryComplete, String.Join("; ", status.Warnings));
                List<TelemetryRecord> raw = await TelemetryAssert.ReadAsync(path, true, token).ConfigureAwait(false);
                CoreAssert.True(raw.Select(TelemetryJson.ToText).SequenceEqual(memory.Records().Select(TelemetryJson.ToText)), "the file differs from memory");
                TelemetryAssert.Tree(raw);
                List<TelemetryRecord> merged = await TelemetryAssert.ReadAsync(path, false, token).ConfigureAwait(false);
                CoreAssert.True(merged.All(r => r.Status != TelemetryStatusEnum.Running) && merged.Count == raw.Select(r => r.Id).Distinct().Count() && merged[merged.Count - 1] is RunTelemetry, "merged records");
                using (GZipStream gzip = new GZipStream(File.OpenRead(path), CompressionMode.Decompress))
                using (StreamReader text = new StreamReader(gzip)) CoreAssert.Equal(raw.Count, (await text.ReadToEndAsync(token).ConfigureAwait(false)).Count(c => c == '\n'), "lines seen by a common gzip reader");
            }).ConfigureAwait(false);
        }

        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        private static async Task LockedAsync(JsonLinesTelemetrySink sink, string path, CancellationToken token)
        {
            // Nobody else can write to the file on Windows, but a locked range makes a write fail.
            CoreAssert.Throws<IOException>(() => new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite).Dispose(), "a second writer");
            using (FileStream other = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                long end = other.Length;
                other.Lock(end, 1048576);
                bool failed = false;
                try
                {
                    await sink.WriteAsync(new List<TelemetryRecord> { new EventTelemetry { Id = "e", ParentId = "r", Sequence = 2 } }, token).ConfigureAwait(false);
                }
                catch (IOException)
                {
                    failed = true;
                }
                other.Unlock(end, 1048576);
                CoreAssert.True(failed, "writing to a locked range was accepted");
            }
        }

        private static async Task FileRetryAsync(CancellationToken token)
        {
            await TelemetryAssert.InFolderAsync(async folder =>
            {
                string path = Path.Combine(folder, "a.trace.jsonl.gz");
                JsonLinesTelemetrySink sink = new JsonLinesTelemetrySink(path);
                List<TelemetryRecord> one = new List<TelemetryRecord> { new RunTelemetry { Id = "r", Sequence = 1, Status = TelemetryStatusEnum.Running } };
                await sink.WriteAsync(one, token).ConfigureAwait(false);
                if (OperatingSystem.IsWindows())
                {
                    await LockedAsync(sink, path, token).ConfigureAwait(false);
                }
                else
                {
                    using (FileStream damage = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite)) damage.Write(new byte[] { 0x1f, 0x8b, 8, 0, 1, 2 });
                }
                await sink.WriteAsync(new List<TelemetryRecord> { new EventTelemetry { Id = "e", ParentId = "r", Sequence = 2 } }, token).ConfigureAwait(false);
                await sink.CompleteAsync(token).ConfigureAwait(false);
                CoreAssert.Equal(2, (await TelemetryAssert.ReadAsync(path, true, token).ConfigureAwait(false)).Count, "records after half a member was written");
                try
                {
                    await sink.WriteAsync(one, token).ConfigureAwait(false);
                    throw new InvalidOperationException("writing after the end was accepted");
                }
                catch (ObjectDisposedException)
                {
                }
            }).ConfigureAwait(false);
        }

        private static async Task CrashRereadAsync(CancellationToken token)
        {
            await TelemetryAssert.InFolderAsync(async folder =>
            {
                string path = Path.Combine(folder, "a.trace.jsonl.gz");
                await TelemetryScript.RunAsync(new TelemetryOptions { BatchSize = 25 }, new JsonLinesTelemetrySink(path)).ConfigureAwait(false);
                byte[] all = await File.ReadAllBytesAsync(path, token).ConfigureAwait(false);
                List<string> whole = (await TelemetryAssert.ReadAsync(path, true, token).ConfigureAwait(false)).Select(TelemetryJson.ToText).ToList();
                int last = 0;
                string cut = Path.Combine(folder, "cut.gz");
                for (int length = 0; length < all.Length; length += Math.Max(1, all.Length / 97))
                {
                    await File.WriteAllBytesAsync(cut, all.AsSpan(0, length).ToArray(), token).ConfigureAwait(false);
                    using (TraceReader reader = TraceReader.Open(cut))
                    {
                        List<string> part = new List<string>();
                        await foreach (TelemetryRecord r in reader.ReadRawAsync(token).ConfigureAwait(false)) part.Add(TelemetryJson.ToText(r));
                        CoreAssert.True(part.SequenceEqual(whole.Take(part.Count)), "wrong records at length " + length);
                        CoreAssert.True(part.Count >= last, "a longer file has fewer records");
                        // Only the checksum at the very end can be absent when every record is there.
                        CoreAssert.True(reader.RunFinished == (part.Count == whole.Count) && reader.DamagedLines == 0, "length " + length + " of " + all.Length + ": finished " + reader.RunFinished + ", damaged " + reader.DamagedLines);
                        last = part.Count;
                    }
                }
                CoreAssert.True(last > whole.Count / 2, "most of the file could not be read: " + last + " of " + whole.Count);
            }).ConfigureAwait(false);
        }

        private static async Task CrashMidRunAsync(CancellationToken token)
        {
            await TelemetryAssert.InFolderAsync(async folder =>
            {
                string path = Path.Combine(folder, "a.trace.jsonl.gz");
                TelemetryRecorder recorder = new TelemetryRecorder("r", new TelemetryOptions { FlushIntervalMs = 0, SpoolDirectory = folder }, new JsonLinesTelemetrySink(path));
                TelemetryScope<CaseTelemetry> c = recorder.Run.Begin(new CaseTelemetry { CaseId = "c", Dimension = "output" });
                TelemetryScope<TrialTelemetry> t = c.Begin(new TrialTelemetry { Trial = 1 });
                t.Event(TelemetryEventEnum.Pause, "waiting");
                await UntilAsync(() => recorder.Status().Delivered == 4, token).ConfigureAwait(false);

                using (TraceReader reader = TraceReader.Open(path))
                {
                    List<TelemetryRecord> records = new List<TelemetryRecord>();
                    await foreach (TelemetryRecord r in reader.ReadAsync(token).ConfigureAwait(false)) records.Add(r);
                    CoreAssert.Equal("Event Ok, Case Interrupted, Trial Interrupted, Run Interrupted", String.Join(", ", records.Select(r => r.Kind + " " + r.Status)), "records of a run in progress");
                    CoreAssert.True(!reader.RunFinished && reader.Dimensions["c"] == "output", "reader");
                }
                await recorder.DisposeAsync().ConfigureAwait(false);
            }).ConfigureAwait(false);
        }

        private static async Task AppendAsync(CancellationToken token)
        {
            await TelemetryAssert.InFolderAsync(async folder =>
            {
                string path = Path.Combine(folder, "a.trace.jsonl.gz");
                await TelemetryScript.RunAsync(new TelemetryOptions { BatchSize = 30 }, new JsonLinesTelemetrySink(path)).ConfigureAwait(false);
                byte[] all = await File.ReadAllBytesAsync(path, token).ConfigureAwait(false);
                await File.WriteAllBytesAsync(path, all.AsSpan(0, all.Length * 2 / 3).ToArray(), token).ConfigureAwait(false);
                int before = (await TelemetryAssert.ReadAsync(path, true, token).ConfigureAwait(false)).Count;
                MemoryTelemetrySink memory = new MemoryTelemetrySink();
                await TelemetryScript.RunAsync(new TelemetryOptions { Part = 1 }, new FanOutTelemetrySink(new ITelemetrySink[] { memory, new JsonLinesTelemetrySink(path, true) })).ConfigureAwait(false);
                List<TelemetryRecord> raw = await TelemetryAssert.ReadAsync(path, true, token).ConfigureAwait(false);
                CoreAssert.Equal(before + memory.Records().Count, raw.Count, "records of both parts");
                TraceValidator v = new TraceValidator();
                foreach (TelemetryRecord r in raw) v.Add(r);
                v.Finish(false);
                CoreAssert.True(v.ProblemCount == 0, String.Join(" ", v.Problems.Take(5)));
                List<TelemetryRecord> merged = await TelemetryAssert.ReadAsync(path, false, token).ConfigureAwait(false);
                CoreAssert.True(merged.Count(r => r is RunTelemetry) == 1 && merged[merged.Count - 1].Status == TelemetryStatusEnum.Ok, "the run");
                CoreAssert.Equal(0, Directory.GetFiles(folder, "*.tmp").Length, "temporary files");

                await TelemetryScript.RunAsync(null, new JsonLinesTelemetrySink(path)).ConfigureAwait(false);
                CoreAssert.True((await TelemetryAssert.ReadAsync(path, true, token).ConfigureAwait(false)).Count < raw.Count, "without append the old file was kept");
            }).ConfigureAwait(false);
        }

        private static async Task ReaderAsync(CancellationToken token)
        {
            string text = "{\"kind\":\"Run\",\"id\":\"r\",\"runId\":\"r\",\"sequence\":1,\"status\":\"Running\"}\r\n\nnot json\n{\"kind\":\"Later\",\"id\":\"x\"}\n{\"kind\":\"Event\",\"id\":\"r/event1\",\"message\":\"m\"}";
            using (TraceReader reader = new TraceReader(new MemoryStream(Encoding.UTF8.GetBytes(text))))
            {
                List<TelemetryRecord> records = new List<TelemetryRecord>();
                await foreach (TelemetryRecord r in reader.ReadRawAsync(token).ConfigureAwait(false)) records.Add(r);
                CoreAssert.True(records.Count == 2 && reader.DamagedLines == 1 && reader.UnknownRecords == 1 && !reader.Truncated, "records " + records.Count + ", damaged " + reader.DamagedLines + ", unknown " + reader.UnknownRecords);
                bool refused = false;
                try
                {
                    await foreach (TelemetryRecord r in reader.ReadAsync(token).ConfigureAwait(false)) { }
                }
                catch (InvalidOperationException)
                {
                    refused = true;
                }
                CoreAssert.True(refused, "a second read was accepted");
            }
            foreach (string s in new string[] { "", "\n", "{" })
                using (TraceReader reader = new TraceReader(new MemoryStream(Encoding.UTF8.GetBytes(s))))
                {
                    await foreach (TelemetryRecord r in reader.ReadAsync(token).ConfigureAwait(false)) throw new InvalidOperationException("a record from nothing");
                    CoreAssert.Equal(s == "{", reader.Truncated, "truncated for '" + s + "'");
                }
            CoreAssert.Throws<FileNotFoundException>(() => TraceReader.Open(Path.Combine(Path.GetTempPath(), "waffle-none-" + Guid.NewGuid().ToString("N"))), "no file");
            CoreAssert.Throws<ArgumentNullException>(() => new TraceReader(null!), "null stream");
        }

        private static void Paths()
        {
            CoreAssert.Equal("a/run.trace.jsonl.gz", JsonLinesTelemetrySink.PathFor("a/run.json"), "json report");
            CoreAssert.Equal("run.x.trace.jsonl.gz", JsonLinesTelemetrySink.PathFor("run.x"), "other name");
            CoreAssert.Throws<ArgumentException>(() => JsonLinesTelemetrySink.PathFor(" "), "blank");
            CoreAssert.Throws<ArgumentNullException>(() => new JsonLinesTelemetrySink(null!), "null");
        }

        private static void Validator()
        {
            RunTelemetry run = new RunTelemetry { Id = "r", RunId = "r", Sequence = 1, Status = TelemetryStatusEnum.Running };
            Finds("does not come before", run, new TurnTelemetry { Id = "r/x", ParentId = "gone", Sequence = 2 });
            Finds("no parent", run, new TurnTelemetry { Id = "r/x", Sequence = 2 });
            Finds("comes after", run, new TurnTelemetry { Id = "x", ParentId = "r", Sequence = 1 });
            Finds("ended twice", run, new TurnTelemetry { Id = "x", ParentId = "r", Sequence = 2 }, new TurnTelemetry { Id = "x", ParentId = "r", Sequence = 3 });
            Finds("began twice", run, new TurnTelemetry { Id = "x", ParentId = "r", Sequence = 2, Status = TelemetryStatusEnum.Running }, new TurnTelemetry { Id = "x", ParentId = "r", Sequence = 3, Status = TelemetryStatusEnum.Running });
            Finds("had already ended", run, new TurnTelemetry { Id = "x", ParentId = "r", Sequence = 2 }, new ToolCallTelemetry { Id = "y", ParentId = "x", Sequence = 3 });
            Finds("did not end", run);
            Finds("no run record", new TurnTelemetry { Id = "x", Sequence = 2 });
            Finds("no records");
            Finds("neither a value nor a reason", run, new TurnTelemetry { Id = "x", ParentId = "r", Sequence = 2 });
            Finds("schema version", run, new TurnTelemetry { Id = "x", ParentId = "r", Sequence = 2, SchemaVersion = "2.0" });
            TurnTelemetry both = new TurnTelemetry { Id = "x", ParentId = "r", Sequence = 2, Index = 1 };
            both.SetMissing(TelemetryMissingEnum.NotRecorded, "index", "odd");
            both.Index = 1;
            both.Missing!["index"] = TelemetryMissingEnum.NotRecorded;
            both.Missing["odd"] = TelemetryMissingEnum.NotRecorded;
            Finds("a reason for having none", run, both);
            Finds("unknown field odd", run, both);
        }

        private static void Finds(string problem, params TelemetryRecord[] records)
        {
            TraceValidator v = new TraceValidator();
            foreach (TelemetryRecord r in records) v.Add(r);
            v.Finish(true);
            CoreAssert.True(v.Problems.Any(p => p.Contains(problem, StringComparison.Ordinal)), "'" + problem + "' was not found in: " + String.Join(" ", v.Problems));
        }

        private static async Task UntilAsync(Func<bool> done, CancellationToken token)
        {
            Stopwatch sw = Stopwatch.StartNew();
            while (!done())
            {
                if (sw.Elapsed.TotalSeconds > 30) throw new TimeoutException("the expected state was not reached in 30 seconds");
                await Task.Delay(5, token).ConfigureAwait(false);
            }
        }
    }
}
