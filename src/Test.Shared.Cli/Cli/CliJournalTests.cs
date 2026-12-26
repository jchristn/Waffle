namespace Test.Shared.Cli
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Commands;
    using Waffle.Journaling;
    using Waffle.Reporting;

    /// <summary>
    /// waffle journal: what is listed, what is deleted, and above all what never is.
    /// </summary>
    public static class CliJournalTests
    {
        private const string _Suite = "Cli-Journal";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            string? links = OperatingSystem.IsWindows() ? "needs the right to create links" : null;
            return new TestSuiteDescriptor(_Suite, "CLI: journals of unfinished runs", new List<TestCaseDescriptor>
            {
                Case("List", "Journals are listed with age, size and model, and other files say why they stay", ListAsync),
                Case("DeleteOld", "Only journals older than the age are deleted", DeleteOldAsync),
                Case("DryRun", "A dry run lists what would go and deletes nothing, also with --yes", DryRunAsync),
                Case("Confirm", "Nothing is deleted without --yes or an answer of yes", ConfirmAsync),
                Case("Active", "A journal that a run or a resume holds open stays, and goes afterwards", ActiveAsync),
                Case("RealRun", "The journal of a run that is under way stays", RealRunAsync),
                Case("ResumeActive", "resume refuses the journal of an active run and names its process, also for two at once, and the list marks it", ResumeActiveAsync),
                Case("ResumeDamaged", "resume skips lines that cannot be read with a warning, and the report is whole", ResumeDamagedAsync),
                Case("NotJournals", "Files that are no run journal stay, whatever their name and age", NotJournalsAsync),
                Case("Links", "Nothing is deleted through a link to a file or a folder", LinksAsync, links),
                Case("Recheck", "A journal that was written to after it was listed stays", RecheckAsync),
                Case("ReadOnly", "A journal that cannot be opened for writing stays", ReadOnlyAsync),
                Case("Ages", "Ages take days and hours within their limits", AgesAsync),
                Case("Usage", "Wrong actions and options are usage errors", UsageAsync),
                Case("Automatic", "Neither a run nor a list deletes old journals", AutomaticAsync),
                Case("Guards", "Null and blank arguments are refused, and counts from outside are clamped", GuardsAsync)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body, string? skip = null)
        {
            return new TestCaseDescriptor(_Suite, id, name, body, null, skip);
        }

        private static string JournalFolder(string dir)
        {
            return Path.Combine(dir, "config", "journals");
        }

        private static async Task<string> WriteAsync(string dir, string name, double days, CancellationToken token)
        {
            string path = Path.Combine(JournalFolder(dir), name + ".jsonl");
            using (FileRunJournal journal = new FileRunJournal(path))
            {
                journal.HostData[JournalFiles.ModelKey] = "model-" + name;
                await journal.AppendAsync(new RunJournalEntry { Kind = RunJournalEntryKindEnum.Plan, Plan = new RunJournalPlan { RunId = "r", Trials = 1 } }, token).ConfigureAwait(false);
            }
            Age(path, days);
            return path;
        }

        private static void Age(string path, double days)
        {
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-days));
        }

        private static Task<CliRunResult> InAsync(string dir, CancellationToken token, params string[] args)
        {
            return CliHarness.RunAsync(args, env =>
            {
                env.CurrentDirectory = dir;
                env.ConfigDirectory = Path.Combine(dir, "config");
            }, token);
        }

        private static Task<CliRunResult> DeleteAsync(string dir, CancellationToken token)
        {
            return InAsync(dir, token, "journal", "delete", "--older-than", "30d", "--yes");
        }

        private static async Task ListAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            CliRunResult r = await InAsync(dir, token, "journal", "list").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            CliHarness.Assert(r.Stdout.Length < 1 && r.Stderr.Contains("No journals in ", StringComparison.Ordinal), "an empty folder: " + r.Stderr);
            await WriteAsync(dir, "young", 0.2, token).ConfigureAwait(false);
            string old = await WriteAsync(dir, "old", 40, token).ConfigureAwait(false);
            await File.WriteAllTextAsync(Path.Combine(JournalFolder(dir), "notes.jsonl"), "{}\n", token).ConfigureAwait(false);
            await File.WriteAllTextAsync(Path.Combine(JournalFolder(dir), "notes.txt"), "x", token).ConfigureAwait(false);
            r = await InAsync(dir, token, "journal", "list").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            string[] lines = r.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            CliHarness.Assert(lines.Length == 3 && lines[0].Contains("40 days", StringComparison.Ordinal) && lines[0].Contains(new FileInfo(old).Length + " B", StringComparison.Ordinal) && lines[0].Contains("model-old  old.jsonl", StringComparison.Ordinal), "the oldest first: " + r.Stdout);
            CliHarness.Assert(lines[1].Contains(" 4 h", StringComparison.Ordinal) && lines[2].Contains("(it is not a run journal)", StringComparison.Ordinal), "ages and reasons: " + r.Stdout);
            r = await InAsync(dir, token, "journal", "list", "--older-than", "30d").ConfigureAwait(false);
            CliHarness.Assert(r.Stdout.Contains("old.jsonl", StringComparison.Ordinal) && !r.Stdout.Contains("young", StringComparison.Ordinal) && r.Stderr.Contains("1 journal, ", StringComparison.Ordinal), "a filter: " + r.Stdout + r.Stderr);
        }

        private static async Task DeleteOldAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            string young = await WriteAsync(dir, "young", 29.9, token).ConfigureAwait(false);
            string old = await WriteAsync(dir, "old", 30.1, token).ConfigureAwait(false);
            string elsewhere = Path.Combine(dir, "mine.jsonl");
            File.Copy(old, elsewhere);
            Age(elsewhere, 90);
            string nested = Path.Combine(JournalFolder(dir), "sub", "deep.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(nested)!);
            File.Copy(old, nested);
            Age(nested, 90);
            CliRunResult r = await DeleteAsync(dir, token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            CliHarness.Assert(!File.Exists(old) && File.Exists(young) && File.Exists(elsewhere) && File.Exists(nested), "only the old journal in the folder itself goes");
            CliHarness.Assert(r.Stderr.Contains("Deleted 1 journal, ", StringComparison.Ordinal) && r.Stdout.Contains("old.jsonl", StringComparison.Ordinal), r.Stderr);
            r = await DeleteAsync(dir, token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            CliHarness.Assert(r.Stderr.Contains("No journals to delete", StringComparison.Ordinal), r.Stderr);
        }

        private static async Task DryRunAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            string old = await WriteAsync(dir, "old", 40, token).ConfigureAwait(false);
            foreach (string[] more in new string[][] { Array.Empty<string>(), new string[] { "--yes" } })
            {
                CliRunResult r = await InAsync(dir, token, new string[] { "journal", "delete", "--older-than", "30d", "--dry-run" }.Concat(more).ToArray()).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 0);
                CliHarness.Assert(File.Exists(old) && r.Stdout.Contains("old.jsonl", StringComparison.Ordinal) && r.Stderr.Contains("Nothing was deleted", StringComparison.Ordinal), r.Stderr);
            }
        }

        private static async Task ConfirmAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            string old = await WriteAsync(dir, "old", 40, token).ConfigureAwait(false);
            CliRunResult r = await InAsync(dir, token, "journal", "delete", "--older-than", "30d").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 2);
            CliHarness.Assert(File.Exists(old) && r.Stderr.Contains("--yes", StringComparison.Ordinal), "not interactive: " + r.Stderr);
            foreach (string answer in new string[] { "", "\n", "n\n", "yess\n", "Y\n" })
            {
                r = await CliHarness.RunAsync(new string[] { "journal", "delete", "--older-than", "30d" }, env =>
                {
                    env.ConfigDirectory = Path.Combine(dir, "config");
                    env.StdinRedirected = false;
                    env.Stdin = new StringReader(answer);
                }, token).ConfigureAwait(false);
                bool yes = answer == "Y\n";
                CliHarness.ExpectExit(r, yes ? 0 : 1);
                CliHarness.Assert(File.Exists(old) == !yes && r.Stderr.Contains("cannot be resumed any more. [y/N]", StringComparison.Ordinal), "after the answer '" + answer.Trim() + "': " + r.Stderr);
            }
        }

        private static async Task ActiveAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            string written = await WriteAsync(dir, "written", 40, token).ConfigureAwait(false);
            string held = await WriteAsync(dir, "held", 40, token).ConfigureAwait(false);
            using (FileRunJournal hold = new FileRunJournal(held))
            using (FileRunJournal journal = new FileRunJournal(written))
            {
                await hold.OpenAsync(token).ConfigureAwait(false);
                await journal.AppendAsync(new RunJournalEntry { Kind = RunJournalEntryKindEnum.Resumed }, token).ConfigureAwait(false);
                Age(written, 40);
                CliRunResult r = await DeleteAsync(dir, token).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 0);
                CliHarness.Assert(File.Exists(written) && File.Exists(held) && r.Stderr.Split(JournalCleaner.InUse).Length == 3, "both are in use: " + r.Stderr);
                CliHarness.Assert(JournalCleaner.Delete(written, DateTime.UtcNow) == JournalCleaner.InUse, "also when it was listed before the run began");
            }
            CliHarness.ExpectExit(await DeleteAsync(dir, token).ConfigureAwait(false), 0);
            CliHarness.Assert(!File.Exists(written) && !File.Exists(held), "free again");
        }

        private static async Task RealRunAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            string kept = "";
            CliRunResult inner = new CliRunResult();
            foreach (bool resume in new bool[] { false, true })
            {
                using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    EchoSubject subject = new EchoSubject("m") { CancelSource = stop, CancelAfter = 2 };
                    SynchronousText watch = new SynchronousText(async () =>
                    {
                        string? path = Directory.Exists(JournalFolder(dir)) ? Directory.GetFiles(JournalFolder(dir), "*.jsonl").SingleOrDefault() : null;
                        if (path == null || kept.Length > 0) return;
                        Age(path, 40);
                        kept = path;
                        inner = await DeleteAsync(dir, token).ConfigureAwait(false);
                    });
                    string[] args = resume ? new string[] { "resume", Directory.GetFiles(JournalFolder(dir), "*.jsonl").Single() } : new string[] { "run", "--model", "m", "--dimensions", "output", "--depth", "quick", "--concurrency", "1", "--seed", "4" };
                    CliRunResult r = await CliHarness.RunAsync(args, env =>
                    {
                        env.CurrentDirectory = dir;
                        env.ConfigDirectory = Path.Combine(dir, "config");
                        env.SubjectFactoryOverride = CliHarness.Echo(subject, null);
                        env.Stderr = watch;
                    }, stop.Token).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 130);
                }
                CliHarness.Assert(kept.Length > 0 && File.Exists(kept) && inner.Stderr.Contains(JournalCleaner.InUse, StringComparison.Ordinal), "resume " + resume + ": " + inner.Stderr);
                kept = "";
            }
        }

        private static Task<CliRunResult> EvaluateAsync(string dir, EchoSubject subject, CancellationToken token, params string[] args)
        {
            return CliHarness.RunAsync(args, env =>
            {
                env.CurrentDirectory = dir;
                env.ConfigDirectory = Path.Combine(dir, "config");
                env.SubjectFactoryOverride = CliHarness.Echo(subject, null);
            }, token);
        }

        // Stops a run after a few requests and gives its journal.
        private static async Task<string> StoppedAsync(string dir, CancellationToken token)
        {
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
                CliHarness.ExpectExit(await EvaluateAsync(dir, new EchoSubject("m") { CancelSource = stop, CancelAfter = 20 }, stop.Token, "run", "--model", "m", "--dimensions", "output", "--depth", "quick", "--seed", "3", "--concurrency", "1", "--output", "part.json", "--quiet").ConfigureAwait(false), 130);
            return Directory.GetFiles(JournalFolder(dir)).Single();
        }

        private static async Task ResumeActiveAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            string path = await StoppedAsync(dir, token).ConfigureAwait(false);
            byte[] before = await File.ReadAllBytesAsync(path, token).ConfigureAwait(false);
            using (FileRunJournal run = JournalFiles.Create(path))
            {
                await run.OpenAsync(token).ConfigureAwait(false);
                EchoSubject s = new EchoSubject("m");
                CliRunResult r = await EvaluateAsync(dir, s, token, "resume", path, "--output", "b.json").ConfigureAwait(false);
                CliHarness.Assert(r.ExitCode == 1 && s.Calls == 0 && r.Stderr.Contains("in use by process " + Environment.ProcessId, StringComparison.Ordinal), "refused: " + r.ExitCode + " " + r.Stderr);
                CliHarness.Assert(!File.Exists(Path.Combine(dir, "b.json")), "no report");
                r = await InAsync(dir, token, "resume").ConfigureAwait(false);
                CliHarness.ExpectExit(r, 0);
                CliHarness.Assert(r.Stdout.StartsWith("STILL RUNNING in process " + Environment.ProcessId, StringComparison.Ordinal) && r.Stdout.Contains(path, StringComparison.Ordinal), "the list marks it: " + r.Stdout);
            }
            CliHarness.Assert((await File.ReadAllBytesAsync(path, token).ConfigureAwait(false)).SequenceEqual(before), "the journal is as it was");
            CliHarness.Assert(!File.Exists(FileRunJournal.OwnerPath(path)), "no file with a process id is left");
            CliRunResult free = await InAsync(dir, token, "resume").ConfigureAwait(false);
            CliHarness.Assert(!free.Stdout.Contains("STILL", StringComparison.Ordinal) && free.Stdout.Contains(" trials", StringComparison.Ordinal), "a stopped run: " + free.Stdout);
            // Both begin together. The one that gets the journal finishes the run.
            EchoSubject both = new EchoSubject("m");
            CliRunResult[] two = await Task.WhenAll(Enumerable.Range(0, 2).Select(i => Task.Run(() => EvaluateAsync(dir, both, token, "resume", path, "--quiet", "--output", "two" + i + ".json"), token))).ConfigureAwait(false);
            CliHarness.Assert(two.Count(r => r.ExitCode == 0) == 1 && two.Single(r => r.ExitCode != 0).ExitCode == 1, "one of two: " + String.Join(" | ", two.Select(r => r.ExitCode + " " + r.Stderr)));
        }

        private static async Task ResumeDamagedAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            string path = await StoppedAsync(dir, token).ConfigureAwait(false);
            string[] lines = await File.ReadAllLinesAsync(path, token).ConfigureAwait(false);
            int trial = Array.FindIndex(lines, l => RunJournalJson.Deserialize(l).Kind == RunJournalEntryKindEnum.Trial);
            lines[trial] = lines[trial].Substring(0, 50) + lines[trial + 1];
            await File.WriteAllLinesAsync(path, lines, token).ConfigureAwait(false);
            CliRunResult r = await InAsync(dir, token, "resume").ConfigureAwait(false);
            CliHarness.Assert(r.Stdout.Contains("1 damaged line(s)", StringComparison.Ordinal), "the list says so: " + r.Stdout);
            r = await EvaluateAsync(dir, new EchoSubject("m"), token, "resume", path, "--quiet", "--output", "whole.json").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            CliHarness.Assert(r.Stderr.Contains("Warning: ", StringComparison.Ordinal) && r.Stderr.Contains("cannot be read", StringComparison.Ordinal), "a warning: " + r.Stderr);
            CliHarness.ExpectExit(await EvaluateAsync(dir, new EchoSubject("m"), token, "run", "--model", "m", "--dimensions", "output", "--depth", "quick", "--seed", "3", "--quiet", "--output", "direct.json").ConfigureAwait(false), 0);
            EvaluationReport resumed = JsonReportWriter.Deserialize(await File.ReadAllTextAsync(Path.Combine(dir, "whole.json"), token).ConfigureAwait(false));
            EvaluationReport direct = JsonReportWriter.Deserialize(await File.ReadAllTextAsync(Path.Combine(dir, "direct.json"), token).ConfigureAwait(false));
            CliHarness.Assert(resumed.Complete && resumed.Overall.Score == direct.Overall.Score && resumed.Cases.Sum(c => c.Trials.Count) == direct.Cases.Sum(c => c.Trials.Count), "the scores of a whole run");
        }

        private static async Task NotJournalsAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            string whole = await File.ReadAllTextAsync(await WriteAsync(dir, "journal", 1, token).ConfigureAwait(false), token).ConfigureAwait(false);
            Dictionary<string, string> files = new Dictionary<string, string>
            {
                ["empty.jsonl"] = "", ["blank.jsonl"] = "\n", ["text.jsonl"] = "hello\n", ["object.jsonl"] = "{}\n", ["array.jsonl"] = "[1]\n", ["trace.jsonl"] = "{\"type\":\"run\",\"id\":\"1\"}\n",
                ["cut.jsonl"] = whole.TrimEnd('\n').Substring(0, whole.Length - 5), ["second.jsonl"] = "{}\n" + whole, ["report.json"] = whole, ["journal.jsonl.bak"] = whole
            };
            foreach (KeyValuePair<string, string> file in files)
            {
                string path = Path.Combine(JournalFolder(dir), file.Key);
                await File.WriteAllTextAsync(path, file.Value, token).ConfigureAwait(false);
                Age(path, 400);
            }
            Directory.CreateDirectory(Path.Combine(JournalFolder(dir), "folder.jsonl"));
            CliRunResult r = await DeleteAsync(dir, token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            foreach (string name in files.Keys) CliHarness.Assert(File.Exists(Path.Combine(JournalFolder(dir), name)), name + " was deleted");
            CliHarness.Assert(Directory.Exists(Path.Combine(JournalFolder(dir), "folder.jsonl")) && r.Stderr.Contains("empty.jsonl: it is not a run journal.", StringComparison.Ordinal), r.Stderr);
        }

        private static async Task LinksAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            string other = CliHarness.TempDir();
            string target = await WriteAsync(other, "target", 90, token).ConfigureAwait(false);
            Directory.CreateDirectory(JournalFolder(dir));
            string link = Path.Combine(JournalFolder(dir), "link.jsonl");
            File.CreateSymbolicLink(link, target);
            File.CreateSymbolicLink(Path.Combine(JournalFolder(dir), "dangling.jsonl"), Path.Combine(other, "nothing"));
            CliHarness.ExpectExit(await DeleteAsync(dir, token).ConfigureAwait(false), 0);
            CliHarness.Assert(File.Exists(target) && File.Exists(link), "a linked file and its link stay");
            CliHarness.Assert(JournalCleaner.Delete(link, DateTime.UtcNow) == "it is a symbolic link" && File.Exists(target), "also when asked directly");
            CliHarness.Assert((await InAsync(dir, token, "journal", "list").ConfigureAwait(false)).Stdout.Contains("link.jsonl  (it is a symbolic link)", StringComparison.Ordinal), "the list says so");

            // The journal folder, then the configuration folder, is a link.
            string third = CliHarness.TempDir();
            Directory.CreateDirectory(Path.Combine(third, "config"));
            Directory.CreateSymbolicLink(JournalFolder(third), JournalFolder(other));
            string fourth = CliHarness.TempDir();
            Directory.CreateSymbolicLink(Path.Combine(fourth, "config"), Path.Combine(other, "config"));
            foreach (string linked in new string[] { third, fourth })
            {
                CliRunResult r = await DeleteAsync(linked, token).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 1);
                CliHarness.Assert(File.Exists(target) && r.Stderr.Contains("never deleted through a link", StringComparison.Ordinal), r.Stderr);
                CliHarness.Assert(JournalCleaner.Delete(Path.Combine(JournalFolder(linked), "target.jsonl"), DateTime.UtcNow) != null && File.Exists(target), "also when asked directly");
            }
        }

        private static async Task RecheckAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            string path = await WriteAsync(dir, "a", 40, token).ConfigureAwait(false);
            DateTime before = DateTime.UtcNow.AddDays(-30);
            CliHarness.Assert(JournalCleaner.List(JournalFolder(dir)).Single().KeepReason == null, "it may go when it is listed");
            Age(path, 0);
            CliHarness.Assert(JournalCleaner.Delete(path, before) != null && File.Exists(path), "a run wrote to it since");
            File.SetLastWriteTimeUtc(path, before);
            CliHarness.Assert(JournalCleaner.Delete(path, before) != null && File.Exists(path), "exactly the age is not older");
            Age(path, 31);
            CliHarness.Assert(JournalCleaner.Delete(path, before) == null && !File.Exists(path), "old again");
            CliHarness.Assert(JournalCleaner.Delete(path, before) == "it is gone", "twice");
        }

        private static async Task ReadOnlyAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            string path = await WriteAsync(dir, "a", 40, token).ConfigureAwait(false);
            File.SetAttributes(path, FileAttributes.ReadOnly);
            // The administrator of the computer may write to such a file on Unix.
            if (String.Equals(Environment.UserName, "root", StringComparison.Ordinal)) return;
            CliRunResult r = await DeleteAsync(dir, token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            CliHarness.Assert(File.Exists(path) && r.Stderr.Contains("cannot be opened for writing", StringComparison.Ordinal), r.Stderr);
            File.SetAttributes(path, FileAttributes.Normal);
        }

        private static Task AgesAsync(CancellationToken token)
        {
            CliHarness.Assert(JournalCommand.ParseAge("1h") == TimeSpan.FromHours(1) && JournalCommand.ParseAge("30d") == TimeSpan.FromDays(30) && JournalCommand.ParseAge("3650d") == TimeSpan.FromDays(3650) && JournalCommand.ParseAge("87600h") == TimeSpan.FromDays(3650), "ages within the limits");
            foreach (string bad in new string[] { "", " ", "d", "0h", "0d", "-1d", "+1d", "1.5d", "3651d", "87601h", "99999999999d", "30", "30m", "30D", "30 d", " 30d" })
            {
                bool refused = false;
                try
                {
                    JournalCommand.ParseAge(bad);
                }
                catch (CliUsageException)
                {
                    refused = true;
                }
                CliHarness.Assert(refused, "'" + bad + "' was accepted");
            }
            return Task.CompletedTask;
        }

        private static async Task UsageAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            string old = await WriteAsync(dir, "old", 400, token).ConfigureAwait(false);
            foreach (string args in new string[] { "journal", "journal clean", "journal delete", "journal delete --yes", "journal delete --older-than", "journal delete --older-than x --yes", "journal delete --older-than=0d --yes", "journal list --yes", "journal list --dry-run", "journal delete old --older-than 1d --yes" })
            {
                CliHarness.ExpectExit(await InAsync(dir, token, args.Split(' ')).ConfigureAwait(false), 2);
                CliHarness.Assert(File.Exists(old), "deleted by '" + args + "'");
            }
        }

        private static async Task AutomaticAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            string old = await WriteAsync(dir, "old", 3000, token).ConfigureAwait(false);
            CliHarness.ExpectExit(await InAsync(dir, token, "journal", "list").ConfigureAwait(false), 0);
            CliHarness.ExpectExit(await InAsync(dir, token, "resume").ConfigureAwait(false), 0);
            CliRunResult r = await CliHarness.RunAsync(new string[] { "run", "--model", "m", "--dimensions", "output", "--depth", "quick", "--seed", "4" }, env =>
            {
                env.CurrentDirectory = dir;
                env.ConfigDirectory = Path.Combine(dir, "config");
                env.SubjectFactoryOverride = CliHarness.Echo(null, null);
            }, token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            CliHarness.Assert(File.Exists(old) && Directory.GetFiles(JournalFolder(dir)).Length == 1, "the old journal stays, the one of the complete run is gone");
        }

        private static Task GuardsAsync(CancellationToken token)
        {
            foreach (Action bad in new Action[]
            {
                () => JournalCommand.ParseAge(null!), () => JournalCleaner.FolderProblem(null!), () => JournalCleaner.FolderProblem(" "), () => JournalCleaner.List(null!), () => JournalCleaner.List(""), () => JournalCleaner.Delete(null!, DateTime.UtcNow),
                () => JournalCleaner.Delete(" ", DateTime.UtcNow), () => new JournalFileInfo(null!, DateTime.UtcNow, 0, null, null), () => new JournalFileInfo(" ", DateTime.UtcNow, 0, null, null),
                () => new JournalFileInfo("a", DateTime.UtcNow, 0, null, " ")
            })
            {
                bool refused = false;
                try
                {
                    bad();
                }
                catch (ArgumentException)
                {
                    refused = true;
                }
                CliHarness.Assert(refused, "a bad value was accepted");
            }
            JournalFileInfo info = new JournalFileInfo("a", DateTime.UtcNow.AddDays(1), -1, null, null);
            CliHarness.Assert(info.Bytes == 0 && info.Model == "" && info.Age(DateTime.UtcNow) == TimeSpan.Zero, "values from outside are clamped");
            return Task.CompletedTask;
        }
    }
}
