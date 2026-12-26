namespace Test.Shared.Cli
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Stub;
    using Touchstone.Core;
    using Waffle.Cli;
    using Waffle.Cli.Console;
    using Waffle.Reporting;

    /// <summary>
    /// What only a real process shows: signals, a terminal that is gone and a file that cannot grow. The tool runs against a slow
    /// stub model.
    /// </summary>
    public static class CliProcessTests
    {
        private const string _Suite = "Cli-Process";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            string? unix = OperatingSystem.IsWindows() ? "needs Unix signals and a Unix shell" : null;
            return new TestSuiteDescriptor(_Suite, "CLI: signals, lost terminals and full disks", new List<TestCaseDescriptor>
            {
                Case("Terminate", "SIGTERM and SIGHUP write a partial report, print the resume command and exit 130", TerminateAsync, unix),
                Case("Twice", "A second signal ends the process at once, and the journal resumes", TwiceAsync, unix),
                Case("Nohup", "A process that ignores SIGHUP goes on", NohupAsync, unix),
                Case("Unread", "A run goes on when nobody reads its messages any more", UnreadAsync, unix),
                Case("FullDisk", "A journal that cannot grow is a warning, and the exit code is the one of the run", FullDiskAsync, unix),
                Case("Messages", "Messages that cannot be written are dropped, and other errors are not hidden", MessagesAsync),
                Case("Guards", "Null arguments are refused", GuardsAsync)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body, string? skip = null)
        {
            return new TestCaseDescriptor(_Suite, id, name, body, null, skip);
        }

        private static StubModelServer Slow(int delayMs)
        {
            return new StubModelServer(r => new StubReply { Content = "{}", DelayMs = delayMs });
        }

        // The shell replaces itself with the tool, so the process id is the one of the tool.
        private static Process Start(string dir, StubModelServer server, string before, string after, params string[] more)
        {
            ProcessStartInfo info = new ProcessStartInfo("/bin/bash") { RedirectStandardError = true, RedirectStandardOutput = true, WorkingDirectory = dir };
            info.Environment["WAFFLE_CONFIG_DIR"] = Path.Combine(dir, "config");
            foreach (string a in new string[] { "-c", before + " exec dotnet \"$0\" \"$@\" " + after, typeof(WaffleCli).Assembly.Location }) info.ArgumentList.Add(a);
            foreach (string a in new string[] { "run", "--model", "m", "--endpoint", server.OpenAiEndpoint.ToString(), "--dimensions", "output", "--depth", "quick", "--seed", "3" }.Concat(more)) info.ArgumentList.Add(a);
            return Process.Start(info) ?? throw new InvalidOperationException("The process did not start.");
        }

        private static async Task SignalAsync(Process p, string signal, CancellationToken token)
        {
            using (Process kill = Process.Start(new ProcessStartInfo("/bin/kill", new string[] { "-" + signal, p.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) })) ?? throw new InvalidOperationException("kill did not start."))
                await kill.WaitForExitAsync(token).ConfigureAwait(false);
        }

        private static async Task RequestsAsync(StubModelServer server, int count, CancellationToken token)
        {
            Stopwatch sw = Stopwatch.StartNew();
            while (server.Requests.Count < count)
            {
                if (sw.Elapsed > TimeSpan.FromSeconds(60)) throw new InvalidOperationException("Only " + server.Requests.Count + " requests arrived.");
                await Task.Delay(20, token).ConfigureAwait(false);
            }
        }

        private static async Task ExitAsync(Process p, CancellationToken token)
        {
            try
            {
                await p.WaitForExitAsync(token).WaitAsync(TimeSpan.FromSeconds(60), token).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                p.Kill(true);
                throw new InvalidOperationException("The process did not end.");
            }
        }

        private static async Task<EvaluationReport> ReportAsync(string dir, CancellationToken token)
        {
            return JsonReportWriter.Deserialize(await File.ReadAllTextAsync(Path.Combine(dir, "r.json"), token).ConfigureAwait(false));
        }

        private static async Task ResumeAsync(string dir, CancellationToken token)
        {
            string journal = Directory.GetFiles(Path.Combine(dir, "config", "journals"), "*.jsonl").Single();
            CliRunResult r = await CliHarness.RunAsync(new string[] { "resume", journal, "--quiet", "--output", "r.json" }, e =>
            {
                e.CurrentDirectory = dir;
                e.ConfigDirectory = Path.Combine(dir, "config");
            }, token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            CliHarness.Assert((await ReportAsync(dir, token).ConfigureAwait(false)).Complete, "the resumed run is whole");
        }

        private static async Task TerminateAsync(CancellationToken token)
        {
            foreach (string signal in new string[] { "TERM", "HUP" })
            {
                string dir = CliHarness.TempDir();
                using (StubModelServer server = Slow(300))
                using (Process p = Start(dir, server, "", "", "--output", "r.json"))
                {
                    Task<string> text = p.StandardError.ReadToEndAsync(token);
                    await RequestsAsync(server, 9, token).ConfigureAwait(false);
                    await SignalAsync(p, signal, token).ConfigureAwait(false);
                    await ExitAsync(p, token).ConfigureAwait(false);
                    string said = await text.ConfigureAwait(false);
                    CliHarness.Assert(p.ExitCode == ExitCodes.Canceled, signal + " exits " + p.ExitCode + ": " + said);
                    CliHarness.Assert(said.Contains("writing a partial report", StringComparison.Ordinal) && said.Contains("waffle resume ", StringComparison.Ordinal), signal + ": " + said);
                    EvaluationReport report = await ReportAsync(dir, token).ConfigureAwait(false);
                    CliHarness.Assert(!report.Complete && report.Cases.Sum(c => c.Trials.Count(t => t.Status == TrialStatusEnum.Graded)) > 0, signal + ": the report is partial");
                    await ResumeAsync(dir, token).ConfigureAwait(false);
                }
            }
        }

        private static async Task TwiceAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            using (StubModelServer server = Slow(300))
            using (Process p = Start(dir, server, "", "", "--output", "r.json", "--quiet"))
            {
                Task<string> text = p.StandardError.ReadToEndAsync(token);
                await RequestsAsync(server, 9, token).ConfigureAwait(false);
                using (Process kill = Process.Start(new ProcessStartInfo("/bin/bash", new string[] { "-c", "kill -TERM " + p.Id + "; kill -HUP " + p.Id })) ?? throw new InvalidOperationException("kill did not start."))
                    await kill.WaitForExitAsync(token).ConfigureAwait(false);
                await ExitAsync(p, token).ConfigureAwait(false);
                await text.ConfigureAwait(false);
                CliHarness.Assert(p.ExitCode == 128 + 1 || p.ExitCode == 128 + 15, "ended by the signal: " + p.ExitCode);
                await ResumeAsync(dir, token).ConfigureAwait(false);
            }
        }

        private static async Task NohupAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            using (StubModelServer server = Slow(50))
            using (Process p = Start(dir, server, "trap '' HUP;", "", "--output", "r.json", "--quiet"))
            {
                Task<string> text = p.StandardError.ReadToEndAsync(token);
                await RequestsAsync(server, 5, token).ConfigureAwait(false);
                await SignalAsync(p, "HUP", token).ConfigureAwait(false);
                await ExitAsync(p, token).ConfigureAwait(false);
                CliHarness.Assert(p.ExitCode == 0 && (await ReportAsync(dir, token).ConfigureAwait(false)).Complete, "it went on: " + p.ExitCode + " " + await text.ConfigureAwait(false));
            }
        }

        private static async Task UnreadAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            using (StubModelServer server = Slow(50))
            using (Process p = Start(dir, server, "", "", "--output", "r.json"))
            {
                await RequestsAsync(server, 5, token).ConfigureAwait(false);
                p.StandardError.Close();
                await ExitAsync(p, token).ConfigureAwait(false);
                CliHarness.Assert(p.ExitCode == 0 && (await ReportAsync(dir, token).ConfigureAwait(false)).Complete, "the run is whole: " + p.ExitCode);
            }
        }

        private static async Task FullDiskAsync(CancellationToken token)
        {
            // Blocks of 512 or 1024 bytes: the limit stops the journal early or late in the run. The report goes to a pipe.
            // On Linux, .NET maps its code through a large file, which the limit would stop at the start of the program.
            foreach (int blocks in new int[] { 16, 40 })
            {
                string dir = CliHarness.TempDir();
                using (StubModelServer server = Slow(0))
                using (Process p = Start(dir, server, "export DOTNET_EnableWriteXorExecute=0; trap '' XFSZ; ulimit -f " + blocks + ";", ""))
                {
                    Task<string> said = p.StandardError.ReadToEndAsync(token);
                    Task<string> output = p.StandardOutput.ReadToEndAsync(token);
                    await ExitAsync(p, token).ConfigureAwait(false);
                    CliHarness.Assert(p.ExitCode == 0, "exit code " + p.ExitCode + ": " + await said.ConfigureAwait(false));
                    EvaluationReport report = JsonReportWriter.Deserialize(await output.ConfigureAwait(false));
                    CliHarness.Assert(report.Complete && report.Messages!.Count(m => m.Code == ReportMessageCodes.JournalFailed) == 1, "a whole report with one warning");
                    CliHarness.Assert((await said.ConfigureAwait(false)).Contains("journal", StringComparison.OrdinalIgnoreCase), "the warning is shown: " + await said.ConfigureAwait(false));
                }
            }
        }

        private static async Task MessagesAsync(CancellationToken token)
        {
            StringWriter good = new StringWriter();
            using (MessageWriter w = new MessageWriter(good))
            {
                w.Write('a');
                w.Write("b");
                w.Write(new char[] { 'x', 'c', 'x' }, 1, 1);
                w.WriteLine("d");
                w.WriteLine();
                await w.WriteAsync("e").ConfigureAwait(false);
                await w.WriteLineAsync("f").ConfigureAwait(false);
                await w.WriteLineAsync().ConfigureAwait(false);
                await w.FlushAsync(token).ConfigureAwait(false);
                CliHarness.Assert(good.ToString().ReplaceLineEndings("|") == "abcd||ef||" && w.Encoding.Equals(good.Encoding), good.ToString());
            }
            // A file opened for reading only throws when it is written to, and a closed one is a mistake of the program.
            using (MessageWriter w = new MessageWriter(new StreamWriter(new BrokenStream()) { AutoFlush = true }))
            {
                w.WriteLine("x");
                await w.WriteLineAsync("x").ConfigureAwait(false);
                w.Flush();
            }
            CliHarness.Assert(CliEnvironment.FromProcess().Stderr is MessageWriter, "the tool writes its messages this way");
            StringWriter closed = new StringWriter();
            await closed.DisposeAsync().ConfigureAwait(false);
            CoreAssert.Throws<ObjectDisposedException>(() => new MessageWriter(closed).Write("x"), "refused");
        }

        private static Task GuardsAsync(CancellationToken token)
        {
            CoreAssert.Throws<ArgumentNullException>(() => new MessageWriter(null!), "refused");
            CoreAssert.Throws<ArgumentNullException>(() => new MessageWriter(new StringWriter()).Write((char[])null!, 0, 0), "refused");
            foreach (int[] bad in new int[][] { new int[] { -1, 1 }, new int[] { 0, -1 }, new int[] { 2, 2 }, new int[] { 4, 0 } })
                CoreAssert.Throws<ArgumentOutOfRangeException>(() => new MessageWriter(new StringWriter()).Write(new char[3], bad[0], bad[1]), "range");
            CoreAssert.Throws<ArgumentNullException>(() => new StopSignals(null!), "refused");
            StopSignals signals = new StopSignals(() => true);
            signals.Dispose();
            signals.Dispose();
            return Task.CompletedTask;
        }
    }
}
