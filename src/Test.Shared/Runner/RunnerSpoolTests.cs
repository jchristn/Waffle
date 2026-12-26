namespace Test.Shared.Runner
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Logging;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;
    using Waffle.Runner.Spool;

    /// <summary>
    /// The disk spool: numbering, damage, limits and acknowledgement.
    /// </summary>
    public static class RunnerSpoolTests
    {
        private const string _Suite = "RunnerSpool";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Runner spool", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Numbering", "Messages are numbered from 1 and read back unchanged after a reopen", NumberingAsync),
                new TestCaseDescriptor(_Suite, "TornTail", "A last line cut at any byte is removed and numbering continues", TornTailAsync),
                new TestCaseDescriptor(_Suite, "Damage", "A damaged line in the middle becomes an empty batch marked lost", DamageAsync),
                new TestCaseDescriptor(_Suite, "DamagedName", "A file with an impossible number in its name is left alone and costs no time", DamagedNameAsync),
                new TestCaseDescriptor(_Suite, "Acknowledge", "Acknowledged messages are forgotten, files are deleted and numbering survives", AcknowledgeAsync),
                new TestCaseDescriptor(_Suite, "AcknowledgementFile", "A missing or damaged acknowledgement file only causes messages to be sent again", AcknowledgementFileAsync),
                new TestCaseDescriptor(_Suite, "AcknowledgementLost", "An acknowledgement that cannot be noted loses nothing and damages nothing", AcknowledgementLostAsync),
                new TestCaseDescriptor(_Suite, "LostParts", "A large record that cannot be written counts as one", LostPartsAsync),
                new TestCaseDescriptor(_Suite, "Synchronize", "Numbering continues after messages that only the server still has", SynchronizeAsync),
                new TestCaseDescriptor(_Suite, "End", "Nothing follows the end of a run, also after a reopen", EndAsync),
                new TestCaseDescriptor(_Suite, "WriteFailure", "A failed write throws, leaves the spool intact and later writes continue", WriteFailureAsync),
                new TestCaseDescriptor(_Suite, "Budget", "The budget follows the files and orders what is dropped", BudgetAsync),
                new TestCaseDescriptor(_Suite, "Concurrency", "Parallel writers and a reader see every message once", ConcurrencyAsync),
                new TestCaseDescriptor(_Suite, "Private", "Spool files are readable by their owner only", PrivateAsync),
                new TestCaseDescriptor(_Suite, "Writer", "The record writer batches, splits, removes secrets and counts what it drops", WriterAsync),
                new TestCaseDescriptor(_Suite, "EscapedText", "Text in any language arrives whole, however it is escaped", EscapedTextAsync),
                new TestCaseDescriptor(_Suite, "QueuedCounts", "Records waiting in memory count toward the disk limit", QueuedCountsAsync)
            });
        }

        private static Task EscapedTextAsync(CancellationToken ct)
        {
            return InFolderAsync(folder =>
            {
                RunnerSpoolBudget budget = new RunnerSpoolBudget(1000000000);
                string[] letters = new string[] { "a", "<", "\u00e9", "\u4e2d", "\u0639", "\ud83d\ude00", "\\\"", "\\u0001" };
                int[] sizes = new int[] { 1000, 60000, 500000 };
                using (RunnerSpool spool = Open(folder, budget))
                using (RunnerRecordWriter writer = new RunnerRecordWriter(spool, budget, new RunnerSecrets(), new MemoryRunnerLog(), 1, true, TimeSpan.FromHours(1), () => { }))
                {
                    List<string> sent = new List<string>();
                    foreach (int size in sizes)
                    {
                        foreach (string letter in letters)
                        {
                            string text = String.Concat(Enumerable.Repeat(letter, size / letter.Length));
                            for (int i = 0; i < 1500000 / size && i < 40; i++)
                            {
                                writer.Write("trial", "{\"text\":\"" + text + "\"}", null);
                                sent.Add(text);
                            }
                        }
                        writer.Flush();
                    }
                    CoreAssert.Equal(0L, writer.DroppedRecords, "nothing is lost");
                    RunnerRecordAssembler assembler = new RunnerRecordAssembler();
                    List<string> got = new List<string>();
                    foreach (RunnerRecord part in All(spool).Select(t => (RunnerTelemetryBatch)RunnerProtocol.Deserialize(t)).SelectMany(b => b.Records))
                    {
                        RunnerRecord? whole = assembler.Add(part);
                        if (whole != null) got.Add(whole.Data!.Value.GetProperty("text").GetString()!);
                    }
                    CoreAssert.Equal(sent.Count, got.Count, "records");
                    for (int i = 0; i < sent.Count; i++)
                        CoreAssert.True(got[i] == JsonDocument.Parse("\"" + sent[i] + "\"").RootElement.GetString(), "text of record " + i);
                }
                return Task.CompletedTask;
            });
        }

        private static async Task QueuedCountsAsync(CancellationToken ct)
        {
            await Task.CompletedTask.ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            string folder = Path.Combine(Path.GetTempPath(), "waffle-spool-queued-" + Guid.NewGuid().ToString("N"));
            try
            {
                RunnerSpoolBudget budget = new RunnerSpoolBudget(4000000);
                string content = "{\"content\":\"" + new string('\u00e9', 50000) + "\"}";
                using (RunnerSpool spool = Open(folder, budget))
                {
                    // Two runs share the limit, and neither has written anything when the limit is reached.
                    using (RunnerRecordWriter one = new RunnerRecordWriter(spool, budget, new RunnerSecrets(), new MemoryRunnerLog(), 1, true, TimeSpan.FromHours(1), () => { }))
                    using (RunnerRecordWriter two = new RunnerRecordWriter(spool, budget, new RunnerSecrets(), new MemoryRunnerLog(), 2, true, TimeSpan.FromHours(1), () => { }))
                    {
                        for (int i = 0; i < 100; i++)
                        {
                            one.Write("trial", content, "{}");
                            two.Write("trial", content, "{}");
                        }
                        one.Flush();
                        two.Flush();
                        CoreAssert.True(budget.Bytes > 1000000 && budget.Bytes <= 4000000, "the limit holds: " + budget.Bytes);
                        CoreAssert.True(one.DroppedContent > 0 && two.DroppedContent > 0, "content was dropped and counted");
                        CoreAssert.Equal(0L, one.DroppedRecords + two.DroppedRecords, "the records stay");
                    }
                    // Nothing stays reserved after the queues are written.
                    long free = 4000000L * 8 / 10 - budget.Bytes;
                    CoreAssert.Equal(RunnerSpoolRoomEnum.Plenty, budget.RoomFor(free - 1), "room after writing");
                    using (RunnerRecordWriter lost = new RunnerRecordWriter(spool, budget, new RunnerSecrets(), new MemoryRunnerLog(), 3, true, TimeSpan.FromHours(1), () => { })) lost.Write("trial", "{\"a\":1}", null);
                    CoreAssert.Equal(RunnerSpoolRoomEnum.Plenty, budget.RoomFor(Math.Max(0, 4000000L * 8 / 10 - budget.Bytes - 1)), "a disposed queue frees its room");
                }
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        private static RunnerSpool Open(string folder, RunnerSpoolBudget? budget = null, long segment = 1048576)
        {
            return new RunnerSpool(folder, "r1", 2, budget ?? new RunnerSpoolBudget(1000000000), new RunnerSecrets(), segment);
        }

        private static RunnerRunStateMessage State(int attempt)
        {
            return new RunnerRunStateMessage { State = RunnerRunStateEnum.Running, Attempt = attempt, AtUtc = DateTime.UnixEpoch.AddDays(1) };
        }

        private static RunnerRunCompleted End()
        {
            return new RunnerRunCompleted { Outcome = RunnerRunOutcomeEnum.Completed, Attempt = 1, StartedUtc = DateTime.UnixEpoch.AddDays(1), FinishedUtc = DateTime.UnixEpoch.AddDays(2) };
        }

        private static List<string> All(RunnerSpool spool)
        {
            List<string> ret = new List<string>();
            for (long s = spool.AcknowledgedSequence; spool.ReadAfter(s) is string text; s++) ret.Add(text);
            return ret;
        }

        private static string Attempts(RunnerSpool spool)
        {
            return String.Join(",", All(spool).Select(t => RunnerProtocol.Deserialize(t)).Select(m => m is RunnerRunStateMessage s ? s.Attempt + "@" + s.Sequence : ((RunnerTelemetryBatch)m).Lost ? "lost@" + ((RunnerTelemetryBatch)m).Sequence : "?"));
        }

        private static List<string> Files(string folder)
        {
            return Directory.EnumerateFiles(folder, "spool-*").OrderBy(f => f, StringComparer.Ordinal).ToList();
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

        private static Task NumberingAsync(CancellationToken ct)
        {
            return InFolderAsync(folder =>
            {
                List<string> before;
                using (RunnerSpool spool = Open(folder, null, 500))
                {
                    CoreAssert.Equal(0L, spool.LastSequence, "empty");
                    CoreAssert.True(spool.ReadAfter(0) == null, "nothing to read");
                    for (int i = 1; i <= 10; i++) CoreAssert.Equal((long)i, spool.Append(State(i)), "sequence");
                    before = All(spool);
                }
                CoreAssert.True(Files(folder).Count > 2, "several files");
                RunnerRunStateMessage third = (RunnerRunStateMessage)RunnerProtocol.Deserialize(before[2]);
                CoreAssert.Equal("r1 2 3 r1:2:3", third.RunId + " " + third.LeaseEpoch + " " + third.Sequence + " " + third.DeliveryId, "identity");
                using (RunnerSpool spool = Open(folder, null, 500))
                {
                    CoreAssert.Equal(String.Join("\n", before), String.Join("\n", All(spool)), "texts after a reopen");
                    CoreAssert.Equal(11L, spool.Append(State(11)), "next sequence");
                    CoreAssert.Equal(0L, spool.DamagedMessages, "damaged");
                }
                return Task.CompletedTask;
            });
        }

        private static Task TornTailAsync(CancellationToken ct)
        {
            return InFolderAsync(folder =>
            {
                using (RunnerSpool spool = Open(folder)) for (int i = 1; i <= 3; i++) spool.Append(State(i));
                string file = Files(folder).Single();
                byte[] full = File.ReadAllBytes(file);
                int last = Array.LastIndexOf(full, (byte)'\n', full.Length - 2) + 1;
                for (int length = last; length < full.Length; length++)
                {
                    File.WriteAllBytes(file, full.Take(length).ToArray());
                    using (RunnerSpool spool = Open(folder))
                    {
                        CoreAssert.Equal(2L, spool.LastSequence, "last sequence with " + length + " bytes");
                        CoreAssert.Equal((long)last, new FileInfo(file).Length, "the torn bytes are cut off, so the budget matches the disk");
                        CoreAssert.Equal(3L, spool.Append(State(30)), "next sequence");
                        CoreAssert.Equal("1@1,2@2,30@3", Attempts(spool), "content");
                        CoreAssert.Equal(0L, spool.DamagedMessages, "a torn line was never sent, so nothing was lost");
                    }
                }
                return Task.CompletedTask;
            });
        }

        private static Task DamageAsync(CancellationToken ct)
        {
            return InFolderAsync(folder =>
            {
                using (RunnerSpool spool = Open(folder)) for (int i = 1; i <= 4; i++) spool.Append(State(i));
                string file = Files(folder).Single();
                byte[] full = File.ReadAllBytes(file);
                int line = Array.IndexOf(full, (byte)'\n') + 1;
                int end = Array.IndexOf(full, (byte)'\n', line);
                for (int at = line; at < end; at += 7)
                {
                    byte[] damaged = (byte[])full.Clone();
                    damaged[at] ^= 0x01;
                    File.WriteAllBytes(file, damaged);
                    using (RunnerSpool spool = Open(folder))
                    {
                        CoreAssert.Equal("1@1,lost@2,3@3,4@4", Attempts(spool), "byte " + at);
                        CoreAssert.Equal(1L, spool.DamagedMessages, "damaged");
                    }
                }
                return Task.CompletedTask;
            });
        }

        private static Task DamagedNameAsync(CancellationToken ct)
        {
            return InFolderAsync(folder =>
            {
                using (RunnerSpool spool = Open(folder, null, 500)) for (int i = 1; i <= 10; i++) spool.Append(State(i));
                string last = Files(folder).OrderBy(f => f, StringComparer.Ordinal).Last();
                byte[] content = File.ReadAllBytes(last);
                string far = Path.Combine(folder, "spool-" + RunnerProtocol.MaxSequence.ToString(CultureInfo.InvariantCulture) + ".log");
                File.Move(last, far);
                long before;
                Stopwatch watch = Stopwatch.StartNew();
                using (RunnerSpool spool = Open(folder, null, 500))
                {
                    before = spool.LastSequence;
                    CoreAssert.True(before > 0 && before < 10 && spool.DamagedMessages == 1, "last " + before + ", damaged " + spool.DamagedMessages);
                    CoreAssert.Equal(before + 1, spool.Append(State(11)), "numbering continues");
                }
                CoreAssert.True(watch.Elapsed < TimeSpan.FromSeconds(10), "time " + watch.Elapsed);
                CoreAssert.True(File.ReadAllBytes(far).SequenceEqual(content), "the file is unchanged");
                using (RunnerSpool spool = Open(folder, null, 500)) CoreAssert.Equal(before + 1, spool.LastSequence, "after a reopen");
                return Task.CompletedTask;
            });
        }

        private static Task AcknowledgeAsync(CancellationToken ct)
        {
            return InFolderAsync(folder =>
            {
                RunnerSpoolBudget budget = new RunnerSpoolBudget(1000000);
                using (RunnerSpool spool = Open(folder, budget, 1))
                {
                    for (int i = 1; i <= 5; i++) spool.Append(State(i));
                    CoreAssert.Equal(5, Files(folder).Count, "a file per message");
                    CoreAssert.True(spool.Acknowledge(3), "something new");
                    CoreAssert.True(!spool.Acknowledge(3) && !spool.Acknowledge(1), "nothing new");
                    CoreAssert.Equal(2, Files(folder).Count, "files");
                    CoreAssert.True(spool.ReadAfter(2) == null, "forgotten");
                    CoreAssert.True(spool.Acknowledge(99), "more than exists counts as all");
                    CoreAssert.Equal(5L, spool.AcknowledgedSequence, "acknowledged");
                    CoreAssert.Equal(1, Files(folder).Count, "the last file stays");
                    CoreAssert.Equal(new FileInfo(Files(folder)[0]).Length, budget.Bytes, "budget");
                }
                CoreAssert.Equal(0L, budget.Bytes, "budget after closing");
                using (RunnerSpool spool = Open(folder, budget, 1))
                {
                    CoreAssert.Equal("5 5", spool.LastSequence + " " + spool.AcknowledgedSequence, "after a reopen");
                    CoreAssert.Equal(6L, spool.Append(State(6)), "next");
                }
                return Task.CompletedTask;
            });
        }

        private static Task AcknowledgementLostAsync(CancellationToken ct)
        {
            return InFolderAsync(folder =>
            {
                // A folder in the place of the file makes every write of it fail, on every system.
                string note = Path.Combine(folder, "acknowledged");
                using (RunnerSpool spool = Open(folder, null, 1))
                {
                    for (int i = 1; i <= 4; i++) spool.Append(State(i));
                    Directory.CreateDirectory(note);
                    File.WriteAllText(Path.Combine(note, "x"), "");
                    CoreAssert.True(spool.Acknowledge(3), "the server has them, whatever the disk does");
                    CoreAssert.Equal("3 4", spool.AcknowledgedSequence + " " + spool.LastSequence, "in memory");
                    CoreAssert.Equal(4, Files(folder).Count, "without the note, the files stay");
                }
                Directory.Delete(note, true);
                using (RunnerSpool spool = Open(folder, null, 1))
                {
                    CoreAssert.Equal(0L, spool.DamagedMessages, "nothing is taken for damaged");
                    CoreAssert.Equal("1@1,2@2,3@3,4@4", Attempts(spool), "they are only sent again");
                    CoreAssert.True(spool.Acknowledge(4), "the next one is noted");
                    CoreAssert.Equal(1, Files(folder).Count, "and the files go");
                }
                return Task.CompletedTask;
            });
        }

        private static Task LostPartsAsync(CancellationToken ct)
        {
            // Windows has no permission bits, and the superuser ignores them.
            if (OperatingSystem.IsWindows() || Environment.UserName == "root") return Task.CompletedTask;
            return InFolderAsync(folder =>
            {
                if (OperatingSystem.IsWindows()) return Task.CompletedTask;
                RunnerSpoolBudget budget = new RunnerSpoolBudget(100000000);
                using (RunnerSpool spool = Open(folder, budget, 1))
                using (RunnerRecordWriter writer = new RunnerRecordWriter(spool, budget, new RunnerSecrets(), new MemoryRunnerLog(), 1, true, TimeSpan.FromHours(1), () => { }))
                {
                    byte[] noise = new byte[3000000];
                    for (int i = 0; i < noise.Length; i += 32) System.Security.Cryptography.SHA256.HashData(BitConverter.GetBytes(i)).AsSpan(0, Math.Min(32, noise.Length - i)).CopyTo(noise.AsSpan(i));
                    spool.Append(State(1));
                    writer.Write("trial", "{\"n\":1}", null);
                    writer.Write("trial", "{\"text\":\"" + Convert.ToBase64String(noise) + "\"}", null);
                    writer.Write("trial", "{\"n\":3}", null);
                    File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
                    try
                    {
                        writer.Flush();
                    }
                    finally
                    {
                        File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                    }
                    CoreAssert.Equal("3 3", writer.Records + " " + writer.DroppedRecords, "records and dropped ones");
                }
                return Task.CompletedTask;
            });
        }

        private static Task AcknowledgementFileAsync(CancellationToken ct)
        {
            return InFolderAsync(folder =>
            {
                using (RunnerSpool spool = Open(folder))
                {
                    for (int i = 1; i <= 3; i++) spool.Append(State(i));
                    spool.Acknowledge(2);
                }
                using (RunnerSpool spool = Open(folder)) CoreAssert.Equal("3@3", Attempts(spool), "with the file");
                foreach (string content in new string[] { "", "x", "-4", "99999999999999999999" })
                {
                    File.WriteAllText(Path.Combine(folder, "acknowledged"), content);
                    using (RunnerSpool spool = Open(folder)) CoreAssert.Equal("1@1,2@2,3@3", Attempts(spool), "with '" + content + "'");
                }
                return Task.CompletedTask;
            });
        }

        private static Task SynchronizeAsync(CancellationToken ct)
        {
            return InFolderAsync(folder =>
            {
                using (RunnerSpool spool = Open(folder))
                {
                    for (int i = 1; i <= 3; i++) spool.Append(State(i));
                    spool.Synchronize(2);
                    CoreAssert.Equal("3@3", Attempts(spool), "the server has two");
                    spool.Synchronize(10);
                    CoreAssert.Equal(11L, spool.Append(State(11)), "the server has more than the disk");
                    CoreAssert.Equal(1L, spool.DamagedMessages, "the loss is counted");
                }
                using (RunnerSpool spool = Open(folder)) CoreAssert.Equal("11@11", Attempts(spool), "after a reopen");
                return Task.CompletedTask;
            });
        }

        private static Task EndAsync(CancellationToken ct)
        {
            return InFolderAsync(folder =>
            {
                using (RunnerSpool spool = Open(folder))
                {
                    spool.Append(State(1));
                    CoreAssert.True(!spool.Ended, "not ended");
                    spool.Append(End());
                    CoreAssert.True(spool.Ended, "ended");
                    CoreAssert.Throws<InvalidOperationException>(() => spool.Append(State(2)), "after the end");
                }
                using (RunnerSpool spool = Open(folder))
                {
                    CoreAssert.True(spool.Ended, "ended after a reopen");
                    spool.Acknowledge(2);
                }
                using (RunnerSpool spool = Open(folder)) CoreAssert.True(spool.Ended && spool.ReadAfter(1) == null, "ended when delivered");
                RunnerSpool closed = Open(folder);
                closed.Dispose();
                CoreAssert.Throws<ObjectDisposedException>(() => closed.Append(State(1)), "after closing");
                return Task.CompletedTask;
            });
        }

        private static Task WriteFailureAsync(CancellationToken ct)
        {
            // Windows has no permission bits, and the superuser ignores them.
            if (OperatingSystem.IsWindows() || Environment.UserName == "root") return Task.CompletedTask;
            return InFolderAsync(folder =>
            {
                if (OperatingSystem.IsWindows()) return Task.CompletedTask;
                using (RunnerSpool spool = Open(folder, null, 1))
                {
                    spool.Append(State(1));
                    File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
                    try
                    {
                        CoreAssert.Throws<IOException>(() => spool.Append(State(2)), "no permission");
                        CoreAssert.Equal(1L, spool.LastSequence, "nothing was numbered");
                    }
                    finally
                    {
                        File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                    }
                    CoreAssert.Equal(2L, spool.Append(State(20)), "afterwards");
                    CoreAssert.Equal("1@1,20@2", Attempts(spool), "content");
                }
                return Task.CompletedTask;
            });
        }

        private static Task BudgetAsync(CancellationToken ct)
        {
            RunnerSpoolBudget b = new RunnerSpoolBudget(1000);
            CoreAssert.Equal("Plenty NoContent NoRecords NoRecords Full", String.Join(" ", new long[] { 800, 801, 901, 1000, 1001 }.Select(n => b.RoomFor(n).ToString())), "room");
            CoreAssert.Equal(RunnerSpoolRoomEnum.Plenty, b.RoomFor(-5), "negative");
            CoreAssert.Equal(RunnerSpoolRoomEnum.Full, b.RoomFor(Int64.MaxValue), "huge");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RunnerSpoolBudget(0), "no limit");
            return Task.CompletedTask;
        }

        private static Task ConcurrencyAsync(CancellationToken ct)
        {
            return InFolderAsync(async folder =>
            {
                using (RunnerSpool spool = Open(folder, null, 2000))
                {
                    List<long> read = new List<long>();
                    Task reader = Task.Run(async () =>
                    {
                        while (read.Count < 400)
                        {
                            string? text = spool.ReadAfter(read.Count);
                            if (text == null)
                            {
                                await Task.Delay(1, ct).ConfigureAwait(false);
                                continue;
                            }
                            read.Add(((RunnerSequencedMessage)RunnerProtocol.Deserialize(text)).Sequence);
                            if (read.Count % 50 == 0) spool.Acknowledge(read.Count);
                        }
                    }, ct);
                    await Task.WhenAll(Enumerable.Range(0, 8).Select(t => Task.Run(() =>
                    {
                        for (int i = 1; i <= 50; i++) spool.Append(State(i));
                    }, ct))).ConfigureAwait(false);
                    await reader.WaitAsync(TimeSpan.FromSeconds(60), ct).ConfigureAwait(false);
                    CoreAssert.Equal(String.Join(",", Enumerable.Range(1, 400)), String.Join(",", read), "sequences");
                }
            });
        }

        private static Task PrivateAsync(CancellationToken ct)
        {
            return InFolderAsync(parent =>
            {
                if (OperatingSystem.IsWindows()) return Task.CompletedTask;
                string folder = Path.Combine(parent, "spool");
                using (RunnerSpool spool = Open(folder))
                {
                    spool.Append(State(1));
                    spool.Acknowledge(1);
                }
                CoreAssert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(folder), "folder");
                foreach (string file in Directory.EnumerateFiles(folder)) CoreAssert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(file), Path.GetFileName(file));
                return Task.CompletedTask;
            });
        }

        private static Task WriterAsync(CancellationToken ct)
        {
            return InFolderAsync(folder =>
            {
                RunnerSecrets secrets = new RunnerSecrets();
                secrets.Add("secret-value");
                RunnerSpoolBudget budget = new RunnerSpoolBudget(100000000);
                int written = 0;
                using (RunnerSpool spool = Open(folder, budget))
                using (RunnerRecordWriter writer = new RunnerRecordWriter(spool, budget, secrets, new MemoryRunnerLog(), 3, true, TimeSpan.FromHours(1), () => written++))
                {
                    for (int i = 0; i < 1200; i++) writer.Write("trial", "{\"v\":\"secret-value\"}", null);
                    CoreAssert.Equal(0L, spool.LastSequence, "nothing is written before the interval");
                    writer.Flush();
                    List<RunnerTelemetryBatch> batches = All(spool).Select(t => (RunnerTelemetryBatch)RunnerProtocol.Deserialize(t)).ToList();
                    CoreAssert.Equal("500,500,200", String.Join(",", batches.Select(b => b.Records.Count)), "batches");
                    CoreAssert.True(batches.All(b => b.Records.All(r => r.Attempt == 3 && r.Data!.Value.GetProperty("v").GetString() == "***")), "secrets are gone");
                    CoreAssert.Throws<ArgumentException>(() => writer.Write("report", "{}", null), "a report through the wrong door");
                    CoreAssert.Throws<ArgumentNullException>(() => writer.Write("trial", null!, null), "null");
                    CoreAssert.True(writer.WriteReport("{\"a\":1}"), "report");
                    CoreAssert.Equal("1201 0 0", writer.Records + " " + writer.DroppedRecords + " " + writer.DroppedContent, "counts");
                    CoreAssert.True(written > 0, "the link is told");
                    budget.MaxBytes = budget.Bytes;
                    writer.Write("trial", "{}", null);
                    CoreAssert.Equal(1L, writer.DroppedRecords, "dropped when full");
                    CoreAssert.True(!writer.WriteReport("{\"a\":1}"), "no room for a report");
                }
                using (RunnerSpool spool = Open(Path.Combine(folder, "b"), budget))
                {
                    budget.MaxBytes = 100000000;
                    using (RunnerRecordWriter writer = new RunnerRecordWriter(spool, budget, secrets, new MemoryRunnerLog(), 1, false, TimeSpan.FromMilliseconds(10), () => written++))
                    {
                        writer.Write("trial", "{\"full\":1}", "{\"short\":1}");
                        CoreAssert.True(SpinWait.SpinUntil(() => spool.LastSequence == 1, 10000), "the timer writes");
                        CoreAssert.True(All(spool)[0].Contains("short", StringComparison.Ordinal), "without content when capture is off");
                    }
                }
                return Task.CompletedTask;
            });
        }
    }
}
