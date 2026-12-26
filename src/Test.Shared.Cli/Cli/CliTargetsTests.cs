namespace Test.Shared.Cli
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Cli.Commands;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// What a command finds out before it sends its first request: files that cannot be written, names that --fail-under
    /// cannot use and a missing model. And that a report that cannot be written afterwards is not lost.
    /// </summary>
    public static class CliTargetsTests
    {
        private const string _Suite = "Cli-Targets";
        private static readonly string[] _Run = new string[] { "run", "--model", "m", "--dimensions", "output", "--depth", "quick", "--quiet" };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            string? rights = OperatingSystem.IsWindows() || Environment.UserName == "root" ? "needs a user whom file rights stop" : null;
            return new TestSuiteDescriptor(_Suite, "CLI: checks before the first request, and reports that cannot be written", new List<TestCaseDescriptor>
            {
                Case("Refused", "Each output option of each command is refused before a request when its file cannot be written", RefusedAsync),
                Case("Rights", "Folders and files without write permission are refused and stay as they are", RightsAsync, rights),
                Case("NothingLeft", "The check leaves no file or folder behind and does not change a file", NothingLeftAsync),
                Case("Links", "The check follows links, and a link to nothing is written through", LinksAsync, OperatingSystem.IsWindows() ? "needs the right to create links" : null),
                Case("SameFile", "Two options that name one file are a usage error", SameFileAsync),
                Case("LostLater", "A report that cannot be written after the run exits 1, names the option and prints a command that writes it", LostLaterAsync),
                Case("LostOne", "When one of several files fails, the others are written", LostOneAsync),
                Case("LostWithoutJournal", "Without a journal the report goes to stdout", LostWithoutJournalAsync),
                Case("LostPerf", "A performance result that cannot be written goes to stdout", LostPerfAsync),
                Case("ResumeElsewhere", "A stored target that is gone is refused, or left out when another one is given", ResumeElsewhereAsync),
                Case("FailUnder", "Unknown names of --fail-under exit 2 before a request, also in a dry run and in a resume", FailUnderAsync),
                Case("Model", "A command without --model takes the name of its program, and a harness must name its model", ModelAsync),
                Case("Texts", "Small amounts and words of a command line keep their meaning", TextsAsync)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body, string? skip = null)
        {
            return new TestCaseDescriptor(_Suite, id, name, body, null, skip);
        }

        private static Task<CliRunResult> InAsync(string dir, EchoSubject subject, CancellationToken token, IEnumerable<string> args)
        {
            return CliHarness.RunAsync(args.ToArray(), env =>
            {
                env.CurrentDirectory = dir;
                env.ConfigDirectory = Path.Combine(dir, "config");
                env.SubjectFactoryOverride = CliHarness.Echo(subject, null);
            }, token);
        }

        private static string[] Files(string dir)
        {
            return Directory.EnumerateFileSystemEntries(dir, "*", SearchOption.AllDirectories).Where(f => !f.StartsWith(Path.Combine(dir, "config"), StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal).ToArray();
        }

        // A folder with a file, a folder, a report and labels.
        private static async Task<string> FolderAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            await File.WriteAllTextAsync(Path.Combine(dir, "file"), "mine", token).ConfigureAwait(false);
            Directory.CreateDirectory(Path.Combine(dir, "folder"));
            await File.WriteAllTextAsync(Path.Combine(dir, "report.json"), JsonReportWriter.Serialize(ReportSamples.Make("m", new List<double> { 1 })), token).ConfigureAwait(false);
            await File.WriteAllTextAsync(Path.Combine(dir, "labels.json"), "[]", token).ConfigureAwait(false);
            return dir;
        }

        private static Dictionary<string[], string[]> Commands()
        {
            return new Dictionary<string[], string[]>
            {
                { _Run, new string[] { "--output", "--markdown", "--results-dir", "--journal", "--log-file", "--trace" } },
                { new string[] { "perf", "--model", "m" }, new string[] { "--output", "--trace" } },
                { new string[] { "pack", "run", "go", "--access", "command", "--command", "x", "--yes", "--allow-commands" }, new string[] { "--output", "--trace" } },
                { new string[] { "replay", "report.json", "--judge-model", "j" }, new string[] { "--output", "--markdown" } },
                { new string[] { "judge", "calibrate", "--labels", "labels.json", "--judge-model", "j" }, new string[] { "--output" } }
            };
        }

        private static async Task RefusedAsync(CancellationToken token)
        {
            string dir = await FolderAsync(token).ConfigureAwait(false);
            string[] before = Files(dir);
            foreach (KeyValuePair<string[], string[]> c in Commands())
            {
                foreach (string option in c.Value)
                {
                    foreach (string bad in new string[] { Path.Combine("file", "x"), Path.Combine("file", "sub", "x"), option == "--results-dir" ? "file" : "folder" })
                    {
                        EchoSubject s = new EchoSubject("m");
                        foreach (string[] more in c.Key[0] == "run" || c.Key[0] == "perf" ? new string[][] { Array.Empty<string>(), new string[] { "--dry-run" } } : new string[][] { Array.Empty<string>() })
                        {
                            CliRunResult r = await InAsync(dir, s, token, c.Key.Append(option).Append(bad).Concat(more)).ConfigureAwait(false);
                            string what = String.Join(" ", c.Key.Append(option).Append(bad).Concat(more));
                            CliHarness.Assert(r.ExitCode == 1 && s.Calls == 0, what + " gave " + r.ExitCode + " after " + s.Calls + " requests: " + r.Stderr);
                            CliHarness.Assert(r.Stderr.Contains(option, StringComparison.Ordinal) && r.Stderr.Contains(Path.Combine(dir, bad), StringComparison.Ordinal), what + " names the option and the file: " + r.Stderr);
                        }
                    }
                }
            }
            CliHarness.Assert(Files(dir).SequenceEqual(before) && File.ReadAllText(Path.Combine(dir, "file")) == "mine", "nothing changed: " + String.Join(", ", Files(dir)));
        }

        private static async Task RightsAsync(CancellationToken token)
        {
            if (OperatingSystem.IsWindows()) return;
            string dir = await FolderAsync(token).ConfigureAwait(false);
            string closed = Path.Combine(dir, "folder");
            File.SetUnixFileMode(Path.Combine(dir, "file"), UnixFileMode.UserRead);
            File.SetUnixFileMode(closed, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            try
            {
                foreach (string[] target in new string[][] { new string[] { "--output", "file" }, new string[] { "--output", "folder/r.json" }, new string[] { "--markdown", "folder/a/b/r.md" }, new string[] { "--results-dir", "folder" }, new string[] { "--results-dir", "folder/new" } })
                {
                    EchoSubject s = new EchoSubject("m");
                    CliRunResult r = await InAsync(dir, s, token, _Run.Concat(target)).ConfigureAwait(false);
                    CliHarness.Assert(r.ExitCode == 1 && s.Calls == 0 && r.Stderr.Contains(target[0] + " cannot be written", StringComparison.Ordinal), String.Join(" ", target) + ": " + r.ExitCode + " " + r.Stderr);
                }
                CliHarness.Assert(File.ReadAllText(Path.Combine(dir, "file")) == "mine" && Directory.GetFileSystemEntries(closed).Length == 0, "nothing changed");
            }
            finally
            {
                File.SetUnixFileMode(closed, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }

        private static async Task NothingLeftAsync(CancellationToken token)
        {
            string dir = await FolderAsync(token).ConfigureAwait(false);
            string file = Path.Combine(dir, "file");
            File.SetLastWriteTimeUtc(file, new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc));
            string[] before = Files(dir);
            foreach (string[] target in new string[][] { new string[] { "--output", "file" }, new string[] { "--output", "new.json" }, new string[] { "--markdown", "a/b/c/r.md" }, new string[] { "--results-dir", "folder" }, new string[] { "--results-dir", "x/y" }, new string[] { "--journal", "j/j.jsonl" }, new string[] { "--log-file", "l/w.log" }, new string[] { "--trace", "t/t.gz" } })
            {
                CliHarness.ExpectExit(await InAsync(dir, new EchoSubject("m"), token, _Run.Append("--dry-run").Concat(target)).ConfigureAwait(false), 0);
                List<string> added = Files(dir).Except(before).ToList();
                // The log is written in a dry run too.
                if (target[0] != "--log-file") CliHarness.Assert(added.Count < 1, String.Join(" ", target) + " left " + String.Join(", ", added));
                else Directory.Delete(Path.Combine(dir, "l"), true);
            }
            CliHarness.Assert(File.ReadAllText(file) == "mine" && File.GetLastWriteTimeUtc(file).Year == 2020, "an existing file is not touched");
            CliHarness.ExpectExit(await InAsync(dir, new EchoSubject("m"), token, _Run.Append("--output").Append("a/b/r.json").Append("--markdown").Append("file")).ConfigureAwait(false), 0);
            CliHarness.Assert(File.Exists(Path.Combine(dir, "a", "b", "r.json")) && File.ReadAllText(file).StartsWith('#'), "the run then writes both");
        }

        private static async Task LinksAsync(CancellationToken token)
        {
            string dir = await FolderAsync(token).ConfigureAwait(false);
            File.CreateSymbolicLink(Path.Combine(dir, "dangling"), Path.Combine(dir, "folder", "later.json"));
            File.CreateSymbolicLink(Path.Combine(dir, "nowhere"), Path.Combine(dir, "file", "x"));
            EchoSubject s = new EchoSubject("m");
            CliRunResult r = await InAsync(dir, s, token, _Run.Append("--output").Append("nowhere")).ConfigureAwait(false);
            CliHarness.Assert(r.ExitCode == 1 && s.Calls == 0, "a link into a file: " + r.ExitCode + " " + r.Stderr);
            CliHarness.ExpectExit(await InAsync(dir, s, token, _Run.Append("--output").Append("dangling").Append("--dry-run")).ConfigureAwait(false), 0);
            CliHarness.Assert(Directory.GetFileSystemEntries(Path.Combine(dir, "folder")).Length == 0 && new FileInfo(Path.Combine(dir, "dangling")).LinkTarget != null, "the link stays and its target is not created");
            CliHarness.ExpectExit(await InAsync(dir, s, token, _Run.Append("--output").Append("dangling")).ConfigureAwait(false), 0);
            CliHarness.Assert(File.Exists(Path.Combine(dir, "folder", "later.json")), "written through the link");
            CliHarness.ExpectExit(await InAsync(dir, s, token, _Run.Append("--output").Append("/dev/null").Append("--markdown").Append("/dev/null")).ConfigureAwait(false), 0);
        }

        private static async Task SameFileAsync(CancellationToken token)
        {
            string dir = await FolderAsync(token).ConfigureAwait(false);
            foreach (string[] same in new string[][] { new string[] { "--output", "a.json", "--markdown", "./a.json" }, new string[] { "--output", "a", "--journal", "a" }, new string[] { "--markdown", "a", "--log-file", "folder/../a" } })
            {
                EchoSubject s = new EchoSubject("m");
                CliRunResult r = await InAsync(dir, s, token, _Run.Concat(same)).ConfigureAwait(false);
                CliHarness.Assert(r.ExitCode == 2 && s.Calls == 0 && r.Stderr.Contains(same[0] + " and " + same[2] + " name the same file", StringComparison.Ordinal), String.Join(" ", same) + ": " + r.ExitCode + " " + r.Stderr);
            }
        }

        // A run during which something takes the place of a folder that was fine before.
        private static async Task<CliRunResult> BlockedAsync(string dir, CancellationToken token, params string[] more)
        {
            using (CancellationTokenSource first = new CancellationTokenSource())
            using (first.Token.Register(() => File.WriteAllText(Path.Combine(dir, "out"), "")))
                return await InAsync(dir, new EchoSubject("m") { CancelSource = first, CancelAfter = 1 }, token, more).ConfigureAwait(false);
        }

        private static List<string> ResumeArguments(string stderr)
        {
            string line = stderr.Split('\n').Single(l => l.Contains("waffle resume ", StringComparison.Ordinal));
            string command = line.Substring(line.IndexOf("waffle resume ", StringComparison.Ordinal) + "waffle ".Length).TrimEnd();
            CliHarness.Assert(!command.Contains('\'', StringComparison.Ordinal), "a plain path needs no quotes: " + command);
            return command.Split(' ').ToList();
        }

        private static async Task LostLaterAsync(CancellationToken token)
        {
            foreach (string[] target in new string[][] { new string[] { "--output", "out/r.json" }, new string[] { "--results-dir", "out" }, new string[] { "--markdown", "out/r.md", "--output", "fine.json" } })
            {
                string dir = CliHarness.TempDir();
                CliRunResult r = await BlockedAsync(dir, token, _Run.Concat(target).ToArray()).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 1);
                CliHarness.Assert(r.Stderr.Contains("Error: " + target[0] + " ", StringComparison.Ordinal) && r.Stderr.Contains("could not be written", StringComparison.Ordinal), "names the option: " + r.Stderr);
                List<string> resume = ResumeArguments(r.Stderr);
                EchoSubject none = new EchoSubject("m");
                r = await InAsync(dir, none, token, resume.Append("--output").Append("else.json").Append("--quiet")).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 0);
                CliHarness.Assert(none.Calls == 0 && JsonReportWriter.Deserialize(File.ReadAllText(Path.Combine(dir, "else.json"))).Complete, "the whole report without a request");
            }
            {
                string dir = CliHarness.TempDir();
                CliRunResult r = await BlockedAsync(dir, token, _Run.Append("--output").Append("out/r.json").ToArray()).ConfigureAwait(false);
                File.Delete(Path.Combine(dir, "out"));
                EchoSubject none = new EchoSubject("m");
                CliHarness.ExpectExit(await InAsync(dir, none, token, ResumeArguments(r.Stderr)).ConfigureAwait(false), 0);
                CliHarness.Assert(none.Calls == 0 && File.Exists(Path.Combine(dir, "out", "r.json")), "the printed command as it is, once the cause is gone");
                CliHarness.Assert(Directory.GetFiles(Path.Combine(dir, "config", "journals")).Length == 0, "the journal goes after the report is written");
            }
        }

        private static async Task LostOneAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            CliRunResult r = await BlockedAsync(dir, token, _Run.Concat(new string[] { "--results-dir", "out", "--markdown", "r.md", "--output", "r.json" }).ToArray()).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 1);
            CliHarness.Assert(File.Exists(Path.Combine(dir, "r.md")) && File.Exists(Path.Combine(dir, "r.json")) && r.Stderr.Contains("Error: --results-dir", StringComparison.Ordinal), r.Stderr);
        }

        private static async Task LostWithoutJournalAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            CliRunResult r = await BlockedAsync(dir, token, _Run.Concat(new string[] { "--no-journal", "--output", "out/r.json" }).ToArray()).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 1);
            CliHarness.Assert(JsonReportWriter.Deserialize(r.Stdout).Complete && !r.Stderr.Contains("waffle resume", StringComparison.Ordinal), "the report on stdout: " + r.Stderr);
        }

        private static async Task LostPerfAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            CliRunResult r = await BlockedAsync(dir, token, "perf", "--model", "m", "--probes", "throughput", "--output", "out/p.json").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 1);
            using (JsonDocument doc = JsonDocument.Parse(r.Stdout)) CliHarness.Assert(doc.RootElement.ValueKind == JsonValueKind.Object && r.Stderr.Contains("--output", StringComparison.Ordinal), r.Stderr);
        }

        private static async Task ResumeElsewhereAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            CliRunResult r = await BlockedAsync(dir, token, _Run.Append("--output").Append("out/r.json").ToArray()).ConfigureAwait(false);
            List<string> resume = ResumeArguments(r.Stderr);
            EchoSubject s = new EchoSubject("m");
            r = await InAsync(dir, s, token, resume).ConfigureAwait(false);
            CliHarness.Assert(r.ExitCode == 1 && r.Stderr.Contains("--output cannot be written", StringComparison.Ordinal), "refused before it starts: " + r.Stderr);
            r = await InAsync(dir, s, token, resume.Append("--results-dir").Append("out/x")).ConfigureAwait(false);
            CliHarness.Assert(r.ExitCode == 1 && r.Stderr.Contains("--results-dir cannot be written", StringComparison.Ordinal), "a new target is checked too: " + r.Stderr);
            r = await InAsync(dir, s, token, resume.Append("--results-dir").Append("good")).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            CliHarness.Assert(r.Stderr.Contains("--output of the first run cannot be written any more", StringComparison.Ordinal) && Directory.GetFiles(Path.Combine(dir, "good"), "*.json").Length == 1 && s.Calls == 0, "left out with a warning: " + r.Stderr);
        }

        private static async Task FailUnderAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            foreach (string bad in new string[] { "outptu=0.5", "output=0.5,writing=0.5", "output.jsn=0.5", "Output=0.5", "overal=0.1" })
            {
                foreach (string[] more in new string[][] { Array.Empty<string>(), new string[] { "--dry-run" } })
                {
                    EchoSubject s = new EchoSubject("m");
                    CliRunResult r = await InAsync(dir, s, token, _Run.Append("--fail-under").Append(bad).Concat(more)).ConfigureAwait(false);
                    CliHarness.Assert(r.ExitCode == 2 && s.Calls == 0 && r.Stderr.Contains(bad.Split(',')[^1].Split('=')[0] + ", which this run does not evaluate", StringComparison.Ordinal) && r.Stderr.Contains("output.json", StringComparison.Ordinal), bad + ": " + r.ExitCode + " " + r.Stderr);
                }
            }
            CliHarness.ExpectExit(await InAsync(dir, new EchoSubject("m"), token, _Run.Append("--fail-under").Append("output=0,output.json=0,overall=0")).ConfigureAwait(false), 0);
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                CliRunResult r = await InAsync(dir, new EchoSubject("m") { CancelSource = stop, CancelAfter = 5 }, stop.Token, _Run.Append("--journal").Append("j.jsonl")).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 130);
            }
            EchoSubject again = new EchoSubject("m");
            CliRunResult resumed = await InAsync(dir, again, token, new string[] { "resume", "j.jsonl", "--fail-under", "nothing=1" }).ConfigureAwait(false);
            CliHarness.Assert(resumed.ExitCode == 2 && again.Calls == 0, "resume: " + resumed.ExitCode + " " + resumed.Stderr);
            CliHarness.ExpectExit(await InAsync(dir, again, token, new string[] { "resume", "j.jsonl", "--quiet", "--fail-under", "output=1" }).ConfigureAwait(false), 1);
        }

        private static async Task ModelAsync(CancellationToken token)
        {
            List<SubjectSpec> seen = new List<SubjectSpec>();
            string dir = CliHarness.TempDir();
            async Task<CliRunResult> Go(params string[] args)
            {
                seen.Clear();
                return await CliHarness.RunAsync(args, env =>
                {
                    env.ConfigDirectory = Path.Combine(dir, "config");
                    env.SubjectFactoryOverride = CliHarness.Echo(null, seen);
                }, token).ConfigureAwait(false);
            }

            string tool = Path.Combine(dir, "my-llm.sh");
            foreach (string[] command in new string[][] { new string[] { "run", "--dry-run", "--dimensions", "output" }, new string[] { "check" }, new string[] { "perf", "--dry-run" } })
            {
                CliHarness.ExpectExit(await Go(command.Concat(new string[] { "--access", "command", "--command", tool }).ToArray()).ConfigureAwait(false), 0);
                CliHarness.Assert(seen.Count > 0 && seen.All(s => s.Model == "my-llm.sh"), command[0] + " uses the name of the program");
            }
            CliHarness.ExpectExit(await Go("check", "--access", "command", "--command", tool, "--model", "named").ConfigureAwait(false), 0);
            CliHarness.Assert(seen[0].Model == "named", "a name that was given wins");
            foreach (string[] bad in new string[][] { new string[] { "check" }, new string[] { "check", "--access", "harness", "--harness", "codex", "--yes" }, new string[] { "check", "--access", "command" }, new string[] { "check", "--access", "command", "--command", "/" } })
            {
                CliRunResult r = await Go(bad).ConfigureAwait(false);
                CliHarness.Assert(r.ExitCode == 2 && seen.Count == 0, String.Join(" ", bad) + ": " + r.ExitCode + " " + r.Stderr);
            }
            CliHarness.ExpectExit(await Go("profile", "save", "tool", "--access", "command", "--command", "/bin/one").ConfigureAwait(false), 0);
            await Go("check", "--profile", "tool").ConfigureAwait(false);
            CliHarness.Assert(seen[0].Model == "one", "a saved profile");
            await Go("check", "--profile", "tool", "--command", "/bin/two").ConfigureAwait(false);
            CliHarness.Assert(seen[0].Model == "two", "another command than the saved one is another model: " + seen[0].Model);
            CliHarness.ExpectExit(await Go("profile", "save", "named", "--access", "command", "--command", "/bin/one", "--model", "x").ConfigureAwait(false), 0);
            await Go("check", "--profile", "named", "--command", "/bin/two").ConfigureAwait(false);
            CliHarness.Assert(seen[0].Model == "x", "a saved name stays: " + seen[0].Model);
        }

        private static Task TextsAsync(CancellationToken token)
        {
            foreach (KeyValuePair<decimal, string> t in new Dictionary<decimal, string> { { 0m, "$0.00" }, { 0.00000001m, "less than $0.0001" }, { 0.0001m, "$0.0001" }, { 0.0042m, "$0.0042" }, { 0.05m, "$0.05" }, { 0.1m, "$0.10" }, { 1234.567m, "$1234.57" }, { -1m, "$-1.00" } })
                Core.CoreAssert.Equal(t.Value, CliText.Usd(t.Key), "amount " + t.Key);
            Core.CoreAssert.Equal("a/b-c.jsonl", CliText.Quote("a/b-c.jsonl"), "plain");
            if (OperatingSystem.IsWindows()) Core.CoreAssert.Equal("\"a b\"", CliText.Quote("a b"), "space");
            else
            {
                Core.CoreAssert.Equal("'a b'", CliText.Quote("a b"), "space");
                Core.CoreAssert.Equal("'it'\\''s $x'", CliText.Quote("it's $x"), "quote");
                Core.CoreAssert.Equal("''", CliText.Quote(""), "empty");
            }
            return Task.CompletedTask;
        }
    }
}
