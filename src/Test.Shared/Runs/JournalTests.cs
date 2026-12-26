namespace Test.Shared.Runs
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Journaling;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// The run journal, and resuming a run from every point at which it can stop.
    /// </summary>
    public static class JournalTests
    {
        private const string _Suite = "Journal";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Run journal and resume", new List<TestCaseDescriptor>
            {
                Case("Entries", "A run writes its plan, each attempt, each trial and its end", EntriesAsync),
                Case("EveryCut", "Resuming after any entry gives the scores of an uninterrupted run", EveryCutAsync),
                Case("EveryTornByte", "A last line cut at any byte is ignored, and the file is whole after resuming", EveryTornByteAsync),
                Case("CancelAndResume", "Runs canceled at many points and resumed, some twice, end with the same scores", CancelAndResumeAsync),
                Case("NothingRepeated", "Finished trials are not sent again", NothingRepeatedAsync),
                Case("BudgetOnce", "Usage from before counts toward the limits exactly once, however often a run resumes", BudgetOnceAsync),
                Case("LimitThenRaise", "A run stopped by a limit continues when the limit is raised", LimitThenRaiseAsync),
                Case("CompleteRun", "Resuming a complete run sends nothing and gives the same report", CompleteRunAsync),
                Case("Errors", "Errored trials are finished, and earlier errors do not stop the resumed run early", ErrorsAsync),
                Case("RetryErrors", "Errored trials run again only when asked, and the report counts them", RetryErrorsAsync),
                Case("RetryInterrupted", "An interrupted retry is finished by a plain resume, wherever it stopped", RetryInterruptedAsync),
                Case("RetryTwice", "A second retry adds to the count, and usage keeps every attempt", RetryTwiceAsync),
                Case("RetryLeaves", "Trials that were graded or ran out of time are never repeated", RetryLeavesAsync),
                Case("EndedByErrors", "The journal tells errors from other reasons to stop", EndedByErrorsAsync),
                Case("ToolsUnsupported", "A model found to lack tools is not asked again", ToolsUnsupportedAsync),
                Case("Judged", "Votes and judge requests survive", JudgedAsync),
                Case("Refused", "A changed request, seed, suite, profile or version is refused and named", RefusedAsync),
                Case("Allowed", "Limits, time, concurrency and retries may change", AllowedAsync),
                Case("SeedFromJournal", "A drawn seed comes back from the journal", SeedFromJournalAsync),
                Case("ExistingFile", "A journal that holds a run is not overwritten", ExistingFileAsync),
                Case("BadFiles", "Missing, foreign and damaged files are clear errors", BadFilesAsync),
                Case("FileRights", "Only the owner can read the file", FileRightsAsync),
                Case("Secrets", "Secret values never reach the journal", SecretsAsync),
                Case("Transcripts", "The journal keeps transcripts by the run's own rule and never provider content", TranscriptsAsync),
                Case("WriteFailure", "A failing journal does not stop the run, and the report says so", WriteFailureAsync),
                Case("Concurrent", "Entries from many trials at once stay whole", ConcurrentAsync),
                Case("TwoResumes", "Of many resumes at the same moment one runs, and the others name its process", TwoResumesAsync),
                Case("OneWriter", "A journal has one writer, which others can read but not join, and is free after it", OneWriterAsync),
                Case("DamagedLines", "Lines that cannot be read are skipped when asked, their trials run again, and nothing counts twice", DamagedLinesAsync),
                Case("Owner", "The file with the process id exists while the journal is open, and an ended process is not named", OwnerAsync),
                Case("DeleteOpen", "A journal deletes its file while it holds it", DeleteOpenAsync),
                Case("Guards", "Journal types reject null, blank and disposed use", GuardsAsync)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body)
        {
            return new TestCaseDescriptor(_Suite, id, name, body);
        }

        // Right or wrong depending on the question only, so that every run of a case gives the same answer.
        private static RecordingSubject Model(Action<int>? sent = null)
        {
            int n = 0;
            return new RecordingSubject((q, t) =>
            {
                sent?.Invoke(Interlocked.Increment(ref n));
                t.ThrowIfCancellationRequested();
                SubjectResponse r = RecordingSubject.Red();
                string prompt = q.Messages[^1].Content;
                if (prompt.Sum(c => c) % 3 == 0) r.Content = "blue";
                return Task.FromResult(r);
            });
        }

        private static EvaluationRequest Request(ISubject subject)
        {
            EvaluationRequest r = RunFixture.Request(subject);
            r.Trials = 2;
            r.Variants = 3;
            r.Concurrency = 1;
            r.Transcripts = TranscriptRetentionEnum.All;
            r.Sampling.MaxTokens = 2;
            return r;
        }

        private static WaffleEvaluator Evaluator()
        {
            return SuiteValidationTests.Evaluator();
        }

        private static async Task InFileAsync(Func<string, Task> body)
        {
            string file = Path.Combine(Path.GetTempPath(), "waffle-journal-" + Guid.NewGuid().ToString("N") + ".jsonl");
            try
            {
                await body(file).ConfigureAwait(false);
            }
            finally
            {
                File.Delete(file);
            }
        }

        private static async Task<EvaluationReport> ResumeFileAsync(EvaluationRequest request, string file, CancellationToken token)
        {
            using (FileRunJournal journal = new FileRunJournal(file)) return await Evaluator().ResumeAsync(request, journal, null, token).ConfigureAwait(false);
        }

        // Everything that must not depend on where a run stopped.
        private static string Outcome(EvaluationReport r)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(r.Complete).Append(' ').Append(r.ConfigurationHash).Append(' ').Append(r.Overall.Score?.ToString("R")).Append(' ').Append(r.Overall.Low?.ToString("R")).Append(' ').Append(r.Overall.High?.ToString("R")).Append('\n');
            foreach (DimensionResult d in r.Dimensions) sb.Append(d.Id).Append(' ').Append(d.Score?.ToString("R")).Append(' ').Append(d.Low?.ToString("R")).Append(' ').Append(d.High?.ToString("R")).Append(' ').Append(d.Confidence.Label).Append('\n');
            foreach (CaseResult c in r.Cases)
                sb.Append(c.CaseId).Append(' ').Append(c.Status).Append(' ').Append(c.Score?.ToString("R")).Append(' ')
                    .Append(String.Join(",", c.Trials.Select(t => t.Trial + ":" + t.Status + ":" + t.Score.ToString("R") + ":" + t.Requests + ":" + (t.TranscriptRef != null && r.Transcripts.ContainsKey(t.TranscriptRef)) + ":" + String.Join("+", t.Checks.Select(k => k.Id + k.Status))))).Append('\n');
            return sb.ToString();
        }

        private static async Task EntriesAsync(CancellationToken token)
        {
            MemoryJournal j = new MemoryJournal();
            EvaluationRequest r = Request(Model());
            r.Journal = j;
            EvaluationReport report = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
            List<RunJournalEntry> e = await j.ReadAsync(token).ConfigureAwait(false);
            CoreAssert.True(e.Count == 1 + 18 + 18 + 1 && e[0].Kind == RunJournalEntryKindEnum.Plan && e[^1].Kind == RunJournalEntryKindEnum.Ended && e[^1].Reason == null, "entries: " + e.Count);
            RunJournalPlan p = e[0].Plan!;
            CoreAssert.True(p.RunId == report.RunId && p.Seed == 7 && p.ConfigurationHash == report.ConfigurationHash && p.WaffleVersion == report.Tool.Version && p.Suites.Count == 2 && p.Trials == 18 && p.StartedUtc == report.StartedUtc, "plan");
            CoreAssert.True(e.Where(x => x.Kind == RunJournalEntryKindEnum.Attempt).All(x => x.InputTokens == 10 && x.OutputTokens == 2 && x.CaseId != null && x.Trial > 0), "attempts");
            CoreAssert.True(e.Where(x => x.Kind == RunJournalEntryKindEnum.Trial).All(x => x.Result!.Status == TrialStatusEnum.Graded && x.Transcript != null), "trials");
            CoreAssert.True(j.Lines.All(l => !l.Contains('\n', StringComparison.Ordinal)), "one line each");
        }

        private static async Task EveryCutAsync(CancellationToken token)
        {
            MemoryJournal full = new MemoryJournal();
            EvaluationRequest r = Request(Model());
            r.Journal = full;
            string expected = Outcome(await RunFixture.RunAsync(r, token).ConfigureAwait(false));
            CoreAssert.True(expected.Contains(" 0 ", StringComparison.Ordinal) && expected.Contains(" 1 ", StringComparison.Ordinal), "the model is right on some cases and wrong on others");
            for (int keep = 1; keep <= full.Lines.Count; keep++)
            {
                MemoryJournal cut = new MemoryJournal();
                cut.Lines.AddRange(full.Lines.Take(keep));
                EvaluationRequest again = Request(Model());
                again.Concurrency = 1 + keep % 4;
                EvaluationReport report = await Evaluator().ResumeAsync(again, cut, null, token).ConfigureAwait(false);
                CoreAssert.Equal(expected, Outcome(report), "outcome after " + keep + " entries");
                CoreAssert.True((await cut.ReadAsync(token).ConfigureAwait(false)).Count(e => e.Kind == RunJournalEntryKindEnum.Resumed) >= 1, "the journal notes that the run resumed");
            }
        }

        private static async Task EveryTornByteAsync(CancellationToken token)
        {
            await InFileAsync(async file =>
            {
                EvaluationRequest r = Request(Model());
                r.Dimensions = new List<string> { "code" };
                EvaluationReport whole;
                using (FileRunJournal journal = new FileRunJournal(file))
                {
                    r.Journal = journal;
                    whole = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
                }
                byte[] bytes = await File.ReadAllBytesAsync(file, token).ConfigureAwait(false);
                List<int> ends = new List<int>();
                for (int i = 0; i < bytes.Length; i++) if (bytes[i] == '\n') ends.Add(i + 1);
                // Cut the fifth entry, a trial result, at every seventh byte and just before its line break.
                int start = ends[3];
                int end = ends[4];
                for (int at = start; at < end; at = at + 7 < end || at == end - 1 ? at + 7 : end - 1)
                {
                    await File.WriteAllBytesAsync(file, bytes.Take(at).ToArray(), token).ConfigureAwait(false);
                    EvaluationRequest again = Request(Model());
                    again.Dimensions = new List<string> { "code" };
                    EvaluationReport report = await ResumeFileAsync(again, file, token).ConfigureAwait(false);
                    CoreAssert.Equal(Outcome(whole), Outcome(report), "outcome after a cut at byte " + at);
                    foreach (string line in await File.ReadAllLinesAsync(file, token).ConfigureAwait(false)) RunJournalJson.Deserialize(line);
                }
            }).ConfigureAwait(false);
        }

        private static async Task CancelAndResumeAsync(CancellationToken token)
        {
            string expected = Outcome(await RunFixture.RunAsync(Request(Model()), token).ConfigureAwait(false));
            for (int stop = 1; stop <= 18; stop += 2)
            {
                int at = stop;
                await InFileAsync(async file =>
                {
                    EvaluationReport last;
                    using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
                    using (FileRunJournal journal = new FileRunJournal(file))
                    {
                        EvaluationRequest r = Request(Model(n => { if (n == at) cts.Cancel(); }));
                        r.Concurrency = 3;
                        r.Journal = journal;
                        last = await RunFixture.RunAsync(r, cts.Token).ConfigureAwait(false);
                        CoreAssert.True(!last.Complete, "canceled at request " + at);
                    }
                    string runId = last.RunId;
                    DateTime started = last.StartedUtc;
                    if (at < 12)
                    {
                        using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
                            last = await ResumeFileAsync(Request(Model(n => { if (n == 3) cts.Cancel(); })), file, cts.Token).ConfigureAwait(false);
                        CoreAssert.True(!last.Complete, "canceled again");
                    }
                    last = await ResumeFileAsync(Request(Model()), file, token).ConfigureAwait(false);
                    CoreAssert.Equal(expected, Outcome(last), "outcome after stopping at request " + at);
                    CoreAssert.True(last.RunId == runId && last.StartedUtc == started, "same run id and start");
                }).ConfigureAwait(false);
            }
        }

        // The entries of a run in which the given number of trials had finished.
        private static async Task<MemoryJournal> PartialAsync(int trials, CancellationToken token, Action<EvaluationRequest>? change = null)
        {
            MemoryJournal full = new MemoryJournal();
            EvaluationRequest r = Request(Model());
            change?.Invoke(r);
            r.Journal = full;
            await RunFixture.RunAsync(r, token).ConfigureAwait(false);
            MemoryJournal cut = new MemoryJournal();
            foreach (string line in full.Lines)
            {
                if (cut.Lines.Count(l => RunJournalJson.Deserialize(l).Kind == RunJournalEntryKindEnum.Trial) >= trials) break;
                cut.Lines.Add(line);
            }
            return cut;
        }

        private static async Task NothingRepeatedAsync(CancellationToken token)
        {
            MemoryJournal j = await PartialAsync(5, token).ConfigureAwait(false);
            RecordingSubject s = Model();
            EvaluationReport r = await Evaluator().ResumeAsync(Request(s), j, null, token).ConfigureAwait(false);
            CoreAssert.Equal(13, s.Received.Count, "requests after resuming");
            CoreAssert.True(r.Usage.Requests == 18 && r.Usage.InputTokens == 180 && r.Usage.OutputTokens == 36, r.Usage.Requests + " requests, " + r.Usage.InputTokens + " tokens in the report");
        }

        private static async Task BudgetOnceAsync(CancellationToken token)
        {
            MemoryJournal j = await PartialAsync(5, token).ConfigureAwait(false);
            // 18 trials of 12 tokens are 216, and the last reserves 14. Counting the first five twice would pass 218.
            EvaluationRequest r = Request(Model());
            r.MaxTokensTotal = 218;
            r.MaxRequests = 18;
            using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                EvaluationRequest first = Request(Model(n => { if (n == 4) cts.Cancel(); }));
                first.MaxTokensTotal = 218;
                await Evaluator().ResumeAsync(first, j, null, cts.Token).ConfigureAwait(false);
            }
            // The attempt that was canceled in flight is a request too.
            r.MaxRequests = 19;
            EvaluationReport report = await Evaluator().ResumeAsync(r, j, null, token).ConfigureAwait(false);
            CoreAssert.True(report.Complete && report.Usage.InputTokens + report.Usage.OutputTokens == 216, report.IncompleteReason + " " + report.Usage.InputTokens);

            j = await PartialAsync(5, token).ConfigureAwait(false);
            RecordingSubject s = Model();
            r = Request(s);
            r.MaxTokensTotal = 86;
            report = await Evaluator().ResumeAsync(r, j, null, token).ConfigureAwait(false);
            CoreAssert.True(s.Received.Count == 2 && report.IncompleteReason == "budget cap reached (84 of 86 tokens, the next request could use 14)", s.Received.Count + " requests: " + report.IncompleteReason);
            RecordingSubject none = Model();
            r = Request(none);
            r.MaxTokensTotal = 86;
            report = await Evaluator().ResumeAsync(r, j, null, token).ConfigureAwait(false);
            CoreAssert.True(none.Received.Count == 0 && !report.Complete, "a spent limit sends nothing more");
        }

        private static async Task LimitThenRaiseAsync(CancellationToken token)
        {
            string expected = Outcome(await RunFixture.RunAsync(Request(Model()), token).ConfigureAwait(false));
            MemoryJournal j = new MemoryJournal();
            EvaluationRequest r = Request(Model());
            r.MaxRequests = 4;
            r.Journal = j;
            CoreAssert.True(!(await RunFixture.RunAsync(r, token).ConfigureAwait(false)).Complete, "stopped");
            CoreAssert.True((await j.ReadAsync(token).ConfigureAwait(false))[^1].Reason!.Contains("4 of 4 requests", StringComparison.Ordinal), "the journal has the reason");
            CoreAssert.Equal(expected, Outcome(await Evaluator().ResumeAsync(Request(Model()), j, null, token).ConfigureAwait(false)), "outcome");
        }

        private static async Task CompleteRunAsync(CancellationToken token)
        {
            MemoryJournal j = new MemoryJournal();
            EvaluationRequest r = Request(Model());
            r.Journal = j;
            string expected = Outcome(await RunFixture.RunAsync(r, token).ConfigureAwait(false));
            RecordingSubject s = Model();
            CoreAssert.Equal(expected, Outcome(await Evaluator().ResumeAsync(Request(s), j, null, token).ConfigureAwait(false)), "outcome");
            CoreAssert.Equal(0, s.Received.Count, "requests");
        }

        private static async Task ErrorsAsync(CancellationToken token)
        {
            MemoryJournal j = new MemoryJournal();
            EvaluationRequest r = Request(new RecordingSubject((q, t) => throw new SubjectException("down", 400, false)));
            r.StopAfterIdenticalErrors = 3;
            r.Journal = j;
            await RunFixture.RunAsync(r, token).ConfigureAwait(false);
            RecordingSubject s = Model();
            EvaluationRequest again = Request(s);
            again.MaxErrorRate = 0.05;
            EvaluationReport report = await Evaluator().ResumeAsync(again, j, null, token).ConfigureAwait(false);
            CoreAssert.True(s.Received.Count == 15 && report.Cases.SelectMany(c => c.Trials).Count(t => t.Status == TrialStatusEnum.Error) == 3, s.Received.Count + " requests");
            CoreAssert.True(!report.Complete && report.IncompleteReason!.Contains("3 of 18 trials errored", StringComparison.Ordinal), report.IncompleteReason ?? "complete");
        }

        // The endpoint is away for the given requests, counted from 1.
        private static RecordingSubject Away(int from, int to)
        {
            RecordingSubject good = Model();
            int n = 0;
            return new RecordingSubject((q, t) =>
            {
                int now = Interlocked.Increment(ref n);
                return now >= from && now <= to ? throw new SubjectException("down", 400, false) : good.SendAsync(q, t);
            });
        }

        private static async Task<MemoryJournal> BrokenAsync(CancellationToken token)
        {
            MemoryJournal j = new MemoryJournal();
            EvaluationRequest r = Request(Away(1, 3));
            r.StopAfterIdenticalErrors = 3;
            r.Journal = j;
            CoreAssert.True(!(await RunFixture.RunAsync(r, token).ConfigureAwait(false)).Complete, "errors stop the run");
            return j;
        }

        private static RunJournalSummary Summary(MemoryJournal journal)
        {
            return new RunJournalSummary(journal.Lines.ConvertAll(RunJournalJson.Deserialize));
        }

        private static EvaluationRequest Retry(ISubject subject)
        {
            EvaluationRequest ret = Request(subject);
            ret.RetryErroredTrials = true;
            return ret;
        }

        private static async Task RetryErrorsAsync(CancellationToken token)
        {
            string expected = Outcome(await RunFixture.RunAsync(Request(Model()), token).ConfigureAwait(false));
            MemoryJournal j = await BrokenAsync(token).ConfigureAwait(false);
            RunJournalSummary before = Summary(j);
            CoreAssert.True(before.EndedByErrors && before.RepeatableTrials == 3 && before.FinishedTrials == 3 && before.RepeatedTrials == 0, "summary before");
            RecordingSubject s = Model();
            EvaluationReport report = await Evaluator().ResumeAsync(Retry(s), j, null, token).ConfigureAwait(false);
            CoreAssert.Equal(expected, Outcome(report), "outcome, which includes the configuration hash");
            CoreAssert.True(s.Received.Count == 18 && report.RepeatedTrials == 3 && report.Warnings.Count(w => w.Contains("repeated 3 trial(s)", StringComparison.Ordinal)) == 1, s.Received.Count + " requests, repeated " + report.RepeatedTrials);
            CoreAssert.Equal(21L, (long)report.Usage.Requests, "requests, with the failed first attempts");
            CoreAssert.Equal(3, JsonReportWriter.Deserialize(JsonReportWriter.Serialize(report)).RepeatedTrials ?? 0, "the count in the JSON report");
            RunJournalSummary after = Summary(j);
            CoreAssert.True(!after.EndedByErrors && after.RepeatableTrials == 0 && after.RepeatedTrials == 3 && after.FinishedTrials == 18, "summary after");

            EvaluationRequest plain = Request(Model());
            plain.RetryErroredTrials = true;
            CoreAssert.Equal(null, (await RunFixture.RunAsync(plain, token).ConfigureAwait(false)).RepeatedTrials, "a run that was not resumed");
            CoreAssert.Equal(null, (await Evaluator().ResumeAsync(Request(Model()), await BrokenAsync(token).ConfigureAwait(false), null, token).ConfigureAwait(false)).RepeatedTrials, "a resume that did not ask");
        }

        private static async Task RetryInterruptedAsync(CancellationToken token)
        {
            string expected = Outcome(await RunFixture.RunAsync(Request(Model()), token).ConfigureAwait(false));
            for (int stop = 1; stop <= 17; stop += 2)
            {
                MemoryJournal j = await BrokenAsync(token).ConfigureAwait(false);
                using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    int at = stop;
                    await Evaluator().ResumeAsync(Retry(Model(n => { if (n == at) cts.Cancel(); })), j, null, cts.Token).ConfigureAwait(false);
                }
                CoreAssert.True(!Summary(j).EndedByErrors, "canceled, not ended by errors");
                EvaluationReport report = await Evaluator().ResumeAsync(Request(Model()), j, null, token).ConfigureAwait(false);
                CoreAssert.Equal(expected, Outcome(report), "outcome after a stop at request " + stop);
                CoreAssert.Equal(3, report.RepeatedTrials ?? 0, "repeated after a stop at request " + stop);
            }
        }

        private static async Task RetryTwiceAsync(CancellationToken token)
        {
            string expected = Outcome(await RunFixture.RunAsync(Request(Model()), token).ConfigureAwait(false));
            MemoryJournal j = await BrokenAsync(token).ConfigureAwait(false);
            EvaluationRequest second = Retry(Away(1, 2));
            second.StopAfterIdenticalErrors = 2;
            EvaluationReport report = await Evaluator().ResumeAsync(second, j, null, token).ConfigureAwait(false);
            CoreAssert.True(!report.Complete && report.RepeatedTrials == 3 && Summary(j).EndedByErrors, "the endpoint is away again: " + report.RepeatedTrials);
            report = await Evaluator().ResumeAsync(Retry(Model()), j, null, token).ConfigureAwait(false);
            CoreAssert.Equal(expected, Outcome(report), "outcome");
            CoreAssert.True(report.RepeatedTrials == 5 && report.Usage.Requests == 18 + 3 + 2, "repeated " + report.RepeatedTrials + ", requests " + report.Usage.Requests);
        }

        private static async Task RetryLeavesAsync(CancellationToken token)
        {
            foreach (string policy in new[] { "fail", "error" })
            {
                int n = 0;
                MemoryJournal j = new MemoryJournal();
                RecordingSubject mixed = new RecordingSubject(async (q, t) =>
                {
                    int now = Interlocked.Increment(ref n);
                    if (now == 1) await Task.Delay(Timeout.Infinite, t).ConfigureAwait(false);
                    if (now == 2) throw new SubjectException("down", 400, false);
                    return RecordingSubject.Red();
                });
                EvaluationRequest r = Request(mixed);
                r.TrialTimeoutSeconds = 1;
                r.OnTrialTimeout = policy;
                r.Journal = j;
                r.MaxErrorRate = 0.5;
                EvaluationReport first = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
                List<TrialResult> before = first.Cases.SelectMany(c => c.Trials).ToList();
                CoreAssert.True(before.Count(t => t.TimedOut) == 1 && before.Count(t => t.Status == TrialStatusEnum.Error && !t.TimedOut) == 1, policy + ": one of each");
                CoreAssert.Equal(1, Summary(j).RepeatableTrials, policy + ": repeatable");
                RecordingSubject s = new RecordingSubject();
                EvaluationRequest again = Retry(s);
                again.TrialTimeoutSeconds = 1;
                again.OnTrialTimeout = policy;
                again.MaxErrorRate = 0.5;
                EvaluationReport report = await Evaluator().ResumeAsync(again, j, null, token).ConfigureAwait(false);
                CoreAssert.True(s.Received.Count == 1 && report.RepeatedTrials == 1, policy + ": sent " + s.Received.Count);
                CoreAssert.Equal(1, report.Cases.SelectMany(c => c.Trials).Count(t => t.TimedOut), policy + ": the timed out trial stays");
                // Nothing is left to repeat, so asking again changes nothing.
                RecordingSubject none = new RecordingSubject();
                again.Subject = none;
                CoreAssert.True((await Evaluator().ResumeAsync(again, j, null, token).ConfigureAwait(false)).RepeatedTrials == 1 && none.Received.Count == 0, policy + ": nothing left");
            }
        }

        private static async Task EndedByErrorsAsync(CancellationToken token)
        {
            MemoryJournal rate = new MemoryJournal();
            EvaluationRequest r = Request(Away(5, 9));
            r.Journal = rate;
            r.MaxErrorRate = 0.1;
            await RunFixture.RunAsync(r, token).ConfigureAwait(false);
            CoreAssert.True(Summary(rate).EndedByErrors && Summary(rate).RepeatableTrials == 5, "above the error rate");

            MemoryJournal budget = new MemoryJournal();
            r = Request(Away(2, 5));
            r.Journal = budget;
            r.MaxErrorRate = 0;
            r.MaxRequests = 8;
            CoreAssert.True(!(await RunFixture.RunAsync(r, token).ConfigureAwait(false)).Complete && !Summary(budget).EndedByErrors && Summary(budget).RepeatableTrials == 4, "a spent budget, although trials failed");

            MemoryJournal canceled = new MemoryJournal();
            int sent = 0;
            using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                r = Request(new RecordingSubject((q, t) =>
                {
                    if (Interlocked.Increment(ref sent) == 4) cts.Cancel();
                    throw new SubjectException("down", 400, false);
                }));
                r.Journal = canceled;
                r.StopAfterIdenticalErrors = 0;
                await RunFixture.RunAsync(r, cts.Token).ConfigureAwait(false);
            }
            CoreAssert.True(!Summary(canceled).EndedByErrors, "canceled");

            MemoryJournal complete = new MemoryJournal();
            r = Request(Model());
            r.Journal = complete;
            await RunFixture.RunAsync(r, token).ConfigureAwait(false);
            CoreAssert.True(!Summary(complete).EndedByErrors && Summary(complete).FinishedTrials == 18, "complete");
            CoreAssert.Throws<ArgumentNullException>(() => new RunJournalSummary(null!), "null");
            CoreAssert.Throws<Waffle.Exceptions.WaffleConfigurationException>(() => new RunJournalSummary(new List<RunJournalEntry>()), "empty");
            CoreAssert.Equal(0, new RunJournalEntry { RepeatedTrials = -1 }.RepeatedTrials ?? 1, "clamped");
            CoreAssert.Equal(0, new EvaluationReport { RepeatedTrials = -1 }.RepeatedTrials ?? 1, "clamped in the report");
        }

        private static async Task ToolsUnsupportedAsync(CancellationToken token)
        {
            MemoryJournal j = new MemoryJournal();
            EvaluationRequest Tools(ISubject s)
            {
                return new EvaluationRequest { Subject = s, Seed = 3, Dimensions = new List<string> { "tools" }, Variants = 1, Trials = 1, Concurrency = 1, RetryBaseDelayMs = 0, StopAfterIdenticalErrors = 0 };
            }

            RecordingSubject Lacking()
            {
                return new RecordingSubject((q, t) => q.Tools.Count > 0 ? throw new ToolsUnsupportedException("no tools") : Task.FromResult(RecordingSubject.Red()));
            }

            EvaluationRequest first = Tools(Lacking());
            first.Journal = j;
            WaffleEvaluator ev = new WaffleEvaluator();
            EvaluationReport whole = await ev.RunAsync(first, null, token).ConfigureAwait(false);
            CoreAssert.True((await j.ReadAsync(token).ConfigureAwait(false)).Any(e => e.Kind == RunJournalEntryKindEnum.ToolsUnsupported), "recorded");
            RecordingSubject second = Lacking();
            EvaluationReport report = await ev.ResumeAsync(Tools(second), j, null, token).ConfigureAwait(false);
            CoreAssert.Equal(0, second.Received.Count(q => q.Tools.Count > 0), "requests with tools");
            CoreAssert.Equal(Outcome(whole), Outcome(report), "outcome");
        }

        private static async Task JudgedAsync(CancellationToken token)
        {
            EvaluationRequest With(VotingJudge judge)
            {
                EvaluationRequest r = Request(Model());
                r.Judge = judge;
                r.Votes = 3;
                return r;
            }

            MemoryJournal full = new MemoryJournal();
            EvaluationRequest q = With(new VotingJudge("PPF"));
            q.Journal = full;
            EvaluationReport whole = await RunFixture.RunAsync(q, token).ConfigureAwait(false);
            MemoryJournal cut = new MemoryJournal();
            cut.Lines.AddRange(full.Lines.Take(full.Lines.Count - 8));
            VotingJudge fresh = new VotingJudge("PPF");
            EvaluationReport report = await Evaluator().ResumeAsync(With(fresh), cut, null, token).ConfigureAwait(false);
            CoreAssert.Equal(Outcome(whole), Outcome(report), "outcome");
            CoreAssert.True(report.Cases.Where(c => c.Template == "writing.j").SelectMany(c => c.Trials).All(t => t.Checks[0].Votes!.Count == 3 && t.Checks[0].VoteAgreement != null), "votes");
        }

        private static async Task RefusedAsync(CancellationToken token)
        {
            MemoryJournal j = await PartialAsync(2, token).ConfigureAwait(false);
            int lines = j.Lines.Count;
            async Task Refused(Action<EvaluationRequest> change, params string[] texts)
            {
                RecordingSubject s = Model();
                EvaluationRequest r = Request(s);
                change(r);
                await RunFixture.RefusedAsync(() => Evaluator().ResumeAsync(r, j, null, token), texts).ConfigureAwait(false);
                CoreAssert.True(s.Received.Count == 0 && j.Lines.Count == lines, "nothing sent or written");
            }

            await Refused(r => r.Seed = 8, "seed was 7 and is now 8").ConfigureAwait(false);
            await Refused(r => r.Trials = 3, "trials was 2 and is now 3").ConfigureAwait(false);
            await Refused(r => r.Sampling = new SamplingSettings { Temperature = 0.5 }, "temperature was not set and is now 0.5").ConfigureAwait(false);
            await Refused(r => r.Sampling = new SamplingSettings { Seed = 5 }, "samplingSeed was not set and is now 5").ConfigureAwait(false);
            await Refused(r => r.Subject = Named("another"), "model was recorded and is now another").ConfigureAwait(false);
            await Refused(r => r.Streaming = StreamingModeEnum.On, "streaming was not set and is now on").ConfigureAwait(false);
            await Refused(r => r.Judge = new VotingJudge("P"), "judge was not set and is now voter").ConfigureAwait(false);
            await Refused(r => r.Profile = RunFixture.Profile("\"behavior\":{\"templates\":{\"code.a\":{\"trials\":4}}}"), "behavior.template code.a.trials was not set and is now 4").ConfigureAwait(false);
            await Refused(r => { r.Trials = 4; r.Seed = 9; }, "seed was 7", "trials was 2").ConfigureAwait(false);
            await Refused(r =>
            {
                r.SuiteSources.Clear();
                r.SuiteSources.Add(new InMemorySuiteSource().Add("writing/w.json", RunFixture.Writing).Add("code/c.json", RunFixture.Code.Replace("say red", "please say red", StringComparison.Ordinal)));
            }, "suite fixture-code has changed").ConfigureAwait(false);

            RunJournalEntry plan = RunJournalJson.Deserialize(j.Lines[0]);
            plan.Plan!.WaffleVersion = "0.0.1";
            j.Lines[0] = RunJournalJson.Serialize(plan);
            await Refused(r => { }, "Waffle version was 0.0.1").ConfigureAwait(false);
        }

        private static RecordingSubject Named(string model)
        {
            RecordingSubject s = Model();
            s.Info.Model = model;
            return s;
        }

        private static async Task AllowedAsync(CancellationToken token)
        {
            string expected = Outcome(await RunFixture.RunAsync(Request(Model()), token).ConfigureAwait(false));
            EvaluationRequest r = Request(Model());
            r.Concurrency = 9;
            r.MaxRetries = 1;
            r.RetryBaseDelayMs = 5;
            r.RequestsPerMinute = 100000;
            r.MaxTokensTotal = 100000;
            r.MaxRequests = 100000;
            r.RunTimeoutSeconds = 500;
            r.StepTimeoutSeconds = 400;
            r.PauseBetweenTrialsMs = 1;
            r.StopAfterIdenticalErrors = 9;
            EvaluationReport report = await Evaluator().ResumeAsync(r, await PartialAsync(3, token).ConfigureAwait(false), null, token).ConfigureAwait(false);
            CoreAssert.Equal(expected, Outcome(report), "outcome");
        }

        private static async Task SeedFromJournalAsync(CancellationToken token)
        {
            MemoryJournal j = await PartialAsync(2, token, r => r.Seed = null).ConfigureAwait(false);
            int seed = RunJournalJson.Deserialize(j.Lines[0]).Plan!.Seed;
            EvaluationRequest q = Request(Model());
            q.Seed = null;
            CoreAssert.Equal(seed, (await Evaluator().ResumeAsync(q, j, null, token).ConfigureAwait(false)).Settings.Seed, "seed");
        }

        private static async Task ExistingFileAsync(CancellationToken token)
        {
            await InFileAsync(async file =>
            {
                using (FileRunJournal journal = new FileRunJournal(file))
                {
                    EvaluationRequest r = Request(Model());
                    r.Journal = journal;
                    await RunFixture.RunAsync(r, token).ConfigureAwait(false);
                }
                byte[] before = await File.ReadAllBytesAsync(file, token).ConfigureAwait(false);
                using (FileRunJournal journal = new FileRunJournal(file))
                {
                    RecordingSubject s = Model();
                    EvaluationRequest r = Request(s);
                    r.Journal = journal;
                    await RunFixture.RefusedAsync(() => RunFixture.RunAsync(r, token), "already holds a run").ConfigureAwait(false);
                    CoreAssert.Equal(0, s.Received.Count, "requests");
                }
                byte[] after = await File.ReadAllBytesAsync(file, token).ConfigureAwait(false);
                CoreAssert.Equal(Convert.ToBase64String(before), Convert.ToBase64String(after), "the file");
            }).ConfigureAwait(false);
        }

        private static async Task BadFilesAsync(CancellationToken token)
        {
            await InFileAsync(async file =>
            {
                await RunFixture.RefusedAsync(() => ResumeFileAsync(Request(Model()), file, token), "does not exist").ConfigureAwait(false);
                CoreAssert.True(!File.Exists(file), "resuming does not create a file");
                foreach (string content in new[] { "", "\n", "{\"kind\":\"Trial\"}\n", "{\"kind\":\"Pl" })
                {
                    await File.WriteAllTextAsync(file, content, token).ConfigureAwait(false);
                    await RunFixture.RefusedAsync(() => ResumeFileAsync(Request(Model()), file, token), "not a run journal").ConfigureAwait(false);
                    CoreAssert.Equal(content, await File.ReadAllTextAsync(file, token).ConfigureAwait(false), "the file is untouched");
                }
                await File.WriteAllTextAsync(file, "hello world\nmore\n", token).ConfigureAwait(false);
                await RunFixture.RefusedAsync(() => ResumeFileAsync(Request(Model()), file, token), "Line 1", "damaged").ConfigureAwait(false);
                MemoryJournal good = await PartialAsync(3, token).ConfigureAwait(false);
                good.Lines[3] = good.Lines[3].Substring(0, 20);
                await File.WriteAllTextAsync(file, String.Join("\n", good.Lines) + "\n", token).ConfigureAwait(false);
                await RunFixture.RefusedAsync(() => ResumeFileAsync(Request(Model()), file, token), "Line 4", "damaged").ConfigureAwait(false);
            }).ConfigureAwait(false);
        }

        private static async Task FileRightsAsync(CancellationToken token)
        {
            if (OperatingSystem.IsWindows()) return;
            await InFileAsync(async file =>
            {
                using (FileRunJournal journal = new FileRunJournal(file)) await journal.AppendAsync(new RunJournalEntry { Kind = RunJournalEntryKindEnum.Plan, Plan = new RunJournalPlan() }, token).ConfigureAwait(false);
                if (!OperatingSystem.IsWindows()) CoreAssert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(file), "mode");
            }).ConfigureAwait(false);
        }

        private static async Task SecretsAsync(CancellationToken token)
        {
            const string secret = "sk-\"quoted\"-secret";
            MemoryJournal j = new MemoryJournal();
            EvaluationRequest r = Request(new RecordingSubject((q, t) => RecordingSubject.TemplateOf(q) == "code.a" ? throw new SubjectException("bad key " + secret, 400, false)
                : Task.FromResult(new SubjectResponse { Content = "red " + secret, Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } })));
            r.SecretValues.Add(secret);
            r.StopAfterIdenticalErrors = 0;
            r.Label = secret;
            r.Journal = j;
            await RunFixture.RunAsync(r, token).ConfigureAwait(false);
            string all = String.Join("\n", j.Lines);
            CoreAssert.True(!all.Contains("quoted", StringComparison.Ordinal) && all.Contains("red ***", StringComparison.Ordinal) && all.Contains("bad key ***", StringComparison.Ordinal), "scrubbed");
        }

        private static async Task TranscriptsAsync(CancellationToken token)
        {
            foreach (TranscriptRetentionEnum keep in new[] { TranscriptRetentionEnum.None, TranscriptRetentionEnum.Failed, TranscriptRetentionEnum.All })
            {
                MemoryJournal j = new MemoryJournal();
                EvaluationRequest r = Request(new RecordingSubject((q, t) =>
                {
                    SubjectResponse x = RecordingSubject.Red();
                    x.ProviderContent = "[{\"type\":\"signed\"}]";
                    if (RecordingSubject.TemplateOf(q) == "code.a") x.Content = "blue";
                    return Task.FromResult(x);
                }));
                r.Transcripts = keep;
                r.Journal = j;
                await RunFixture.RunAsync(r, token).ConfigureAwait(false);
                List<RunJournalEntry> trials = (await j.ReadAsync(token).ConfigureAwait(false)).Where(e => e.Kind == RunJournalEntryKindEnum.Trial).ToList();
                int expected = keep == TranscriptRetentionEnum.All ? 18 : keep == TranscriptRetentionEnum.Failed ? 6 : 0;
                CoreAssert.Equal(expected, trials.Count(e => e.Transcript != null), keep.ToString());
                CoreAssert.True(!String.Join("", j.Lines).Contains("signed", StringComparison.Ordinal), "no provider content");
            }
        }

        private static async Task WriteFailureAsync(CancellationToken token)
        {
            EvaluationRequest r = Request(Model());
            MemoryJournal j = new MemoryJournal(5);
            r.Journal = j;
            EvaluationReport report = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
            CoreAssert.True(report.Complete && j.Lines.Count == 5 && report.Warnings.Count(w => w.Contains("disk full", StringComparison.Ordinal)) == 1, String.Join(" / ", report.Warnings));
            // A journal of the application may throw anything. The other trials must not wait forever for the place of a failed one.
            foreach (Func<Exception> failure in new Func<Exception>[] { () => new InvalidOperationException("odd"), () => new ArgumentOutOfRangeException("odd"), () => new OperationCanceledException("odd") })
            {
                r = Request(Model());
                r.Concurrency = 1;
                r.Journal = new MemoryJournal(3, failure);
                report = await RunFixture.RunAsync(r, token).WaitAsync(TimeSpan.FromSeconds(60), token).ConfigureAwait(false);
                CoreAssert.True(report.Complete && report.Warnings.Count(w => w.Contains("odd", StringComparison.Ordinal)) == 1, "goes on: " + String.Join(" / ", report.Warnings));
            }
            RecordingSubject s = Model();
            r = Request(s);
            r.Journal = new MemoryJournal(0);
            await RunFixture.RefusedAsync(() => RunFixture.RunAsync(r, token), "disk full").ConfigureAwait(false);
            CoreAssert.Equal(0, s.Received.Count, "a journal that cannot start stops the run before any request");
        }

        private static async Task ConcurrentAsync(CancellationToken token)
        {
            await InFileAsync(async file =>
            {
                using (FileRunJournal journal = new FileRunJournal(file))
                {
                    await journal.AppendAsync(new RunJournalEntry { Kind = RunJournalEntryKindEnum.Plan, Plan = new RunJournalPlan { RunId = "x" } }, token).ConfigureAwait(false);
                    await Task.WhenAll(Enumerable.Range(1, 300).Select(i => Task.Run(() => journal.AppendAsync(new RunJournalEntry { Kind = RunJournalEntryKindEnum.Attempt, CaseId = new string('c', i), Trial = i }, token), token))).ConfigureAwait(false);
                    List<RunJournalEntry> back = await journal.ReadAsync(token).ConfigureAwait(false);
                    CoreAssert.True(back.Count == 301 && back.Skip(1).All(e => e.CaseId!.Length == e.Trial) && back.Skip(1).Select(e => e.Trial).Distinct().Count() == 300, "every entry is whole");
                }
            }).ConfigureAwait(false);
        }

        // Writes the first trials of a run.
        private static async Task PartialFileAsync(string file, int trials, CancellationToken token)
        {
            await File.WriteAllTextAsync(file, String.Join("\n", (await PartialAsync(trials, token).ConfigureAwait(false)).Lines) + "\n", token).ConfigureAwait(false);
        }

        private static async Task TwoResumesAsync(CancellationToken token)
        {
            string expected = Outcome(await RunFixture.RunAsync(Request(Model()), token).ConfigureAwait(false));
            for (int round = 0; round < 10; round++)
            {
                await InFileAsync(async file =>
                {
                    await PartialFileAsync(file, 5, token).ConfigureAwait(false);
                    TaskCompletionSource refused = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    int sent = 0;
                    int others = 0;
                    List<Task<EvaluationReport?>> all = Enumerable.Range(0, 4).Select(i => Task.Run(async () =>
                    {
                        RecordingSubject subject = new RecordingSubject(async (q, t) =>
                        {
                            Interlocked.Increment(ref sent);
                            // The run that won goes on when the others were refused, so it is active the whole time.
                            await refused.Task.WaitAsync(TimeSpan.FromSeconds(30), t).ConfigureAwait(false);
                            SubjectResponse r = RecordingSubject.Red();
                            if (q.Messages[^1].Content.Sum(c => c) % 3 == 0) r.Content = "blue";
                            return r;
                        });
                        try
                        {
                            using (FileRunJournal journal = new FileRunJournal(file) { NameOwner = true }) return await Evaluator().ResumeAsync(Request(subject), journal, null, token).ConfigureAwait(false);
                        }
                        catch (JournalInUseException ex)
                        {
                            CoreAssert.True(ex.Message.Contains(file, StringComparison.Ordinal) && (ex.ProcessId == null || ex.ProcessId == Environment.ProcessId), "names the journal: " + ex.Message);
                            if (Interlocked.Increment(ref others) == 3) refused.TrySetResult();
                            return null;
                        }
                    }, token)).ToList();
                    EvaluationReport?[] reports = await Task.WhenAll(all).ConfigureAwait(false);
                    CoreAssert.Equal(1, reports.Count(r => r != null), "resumes that ran");
                    CoreAssert.Equal(expected, Outcome(reports.Single(r => r != null)!), "outcome");
                    CoreAssert.Equal(13, sent, "each missing trial is sent once");
                    foreach (string line in await File.ReadAllLinesAsync(file, token).ConfigureAwait(false)) RunJournalJson.Deserialize(line);
                }).ConfigureAwait(false);
            }
        }

        private static async Task OneWriterAsync(CancellationToken token)
        {
            await InFileAsync(async file =>
            {
                RunJournalEntry plan = new RunJournalEntry { Kind = RunJournalEntryKindEnum.Plan, Plan = new RunJournalPlan { RunId = "x" } };
                using (FileRunJournal first = new FileRunJournal(file) { NameOwner = true })
                using (FileRunJournal second = new FileRunJournal(file))
                {
                    await first.AppendAsync(plan, token).ConfigureAwait(false);
                    for (int i = 0; i < 3; i++)
                    {
                        try
                        {
                            await (i == 0 ? second.OpenAsync(token) : second.AppendAsync(plan, token)).ConfigureAwait(false);
                            throw new InvalidOperationException("A second writer was let in.");
                        }
                        catch (JournalInUseException ex)
                        {
                            CoreAssert.True(ex.ProcessId == Environment.ProcessId && ex.Message.Contains("process " + Environment.ProcessId, StringComparison.Ordinal), "names the process: " + ex.Message);
                        }
                    }
                    CoreAssert.Equal(1, (await second.ReadAsync(token).ConfigureAwait(false)).Count, "entries seen by another object");
                    using (FileStream reader = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) CoreAssert.True(reader.Length > 0, "other programs can read");
                    await first.OpenAsync(token).ConfigureAwait(false);
                    await first.AppendAsync(new RunJournalEntry { Kind = RunJournalEntryKindEnum.Attempt, CaseId = "c", Trial = 1 }, token).ConfigureAwait(false);
                    first.Dispose();
                    await second.OpenAsync(token).ConfigureAwait(false);
                    CoreAssert.Equal(2, (await second.ReadAsync(token).ConfigureAwait(false)).Count, "free again, with every entry");
                }
            }).ConfigureAwait(false);
        }

        private static async Task DamagedLinesAsync(CancellationToken token)
        {
            MemoryJournal full = new MemoryJournal();
            EvaluationRequest r = Request(Model());
            r.Journal = full;
            EvaluationReport whole = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
            List<int> trials = Enumerable.Range(0, full.Lines.Count).Where(i => RunJournalJson.Deserialize(full.Lines[i]).Kind == RunJournalEntryKindEnum.Trial).ToList();
            List<string[]> cases = new List<string[]>();
            foreach (string bad in new[] { full.Lines[trials[2]].Substring(0, 30), full.Lines[trials[2]].Substring(40), "", "\0\0\0\0", "null", "[]", "{\"kind\":\"Trial\"}", "{\"kind\":\"Trial\",\"caseId\":\"" }) cases.Add(new[] { bad });
            foreach (string[] one in cases)
            {
                await InFileAsync(async file =>
                {
                    List<string> lines = new List<string>(full.Lines);
                    // One trial is damaged, and another line is two lines written into each other.
                    lines[trials[2]] = one[0];
                    lines[trials[5]] = lines[trials[5]].Insert(25, lines[trials[6]]);
                    await File.WriteAllTextAsync(file, String.Join("\n", lines) + "\n", token).ConfigureAwait(false);
                    await RunFixture.RefusedAsync(() => ResumeFileAsync(Request(Model()), file, token), "Line", "damaged").ConfigureAwait(false);
                    RecordingSubject s = Model();
                    using (FileRunJournal journal = new FileRunJournal(file) { SkipDamagedLines = true })
                    {
                        EvaluationReport report = await Evaluator().ResumeAsync(Request(s), journal, null, token).ConfigureAwait(false);
                        CoreAssert.Equal(Outcome(whole), Outcome(report), "outcome with '" + one[0] + "'");
                        CoreAssert.Equal(2, s.Received.Count, "only the two trials run again");
                        // Both were paid for twice, and the usage says so. All others count once.
                        CoreAssert.Equal(whole.Usage.InputTokens / 18 * 20, report.Usage.InputTokens, "tokens");
                        CoreAssert.Equal(one[0].Length < 1 ? 1 : 2, journal.DamagedLines, "damaged lines");
                    }
                    List<string> after = (await File.ReadAllTextAsync(file, token).ConfigureAwait(false)).Split('\n').ToList();
                    CoreAssert.Equal(String.Join("\n", lines), String.Join("\n", after.Take(lines.Count)), "the damaged original stays");
                    using (FileRunJournal journal = new FileRunJournal(file) { SkipDamagedLines = true })
                    {
                        s = Model();
                        CoreAssert.Equal(Outcome(whole), Outcome(await Evaluator().ResumeAsync(Request(s), journal, null, token).ConfigureAwait(false)), "a second time");
                        CoreAssert.Equal(0, s.Received.Count, "nothing is left to run");
                    }
                }).ConfigureAwait(false);
            }
            await InFileAsync(async file =>
            {
                await File.WriteAllTextAsync(file, "x" + String.Join("\n", full.Lines) + "\n", token).ConfigureAwait(false);
                using (FileRunJournal journal = new FileRunJournal(file) { SkipDamagedLines = true })
                    await RunFixture.RefusedAsync(() => Evaluator().ResumeAsync(Request(Model()), journal, null, token), "Line 1", "damaged").ConfigureAwait(false);
            }).ConfigureAwait(false);
        }

        private static async Task OwnerAsync(CancellationToken token)
        {
            await InFileAsync(async file =>
            {
                string owner = FileRunJournal.OwnerPath(file);
                CoreAssert.True(FileRunJournal.OwnerOf(file) == null, "no file");
                await PartialFileAsync(file, 1, token).ConfigureAwait(false);
                using (FileRunJournal journal = new FileRunJournal(file) { NameOwner = true })
                {
                    CoreAssert.True(!File.Exists(owner), "not before it is open");
                    await journal.OpenAsync(token).ConfigureAwait(false);
                    CoreAssert.True(FileRunJournal.OwnerOf(file) == Environment.ProcessId, "this process");
                }
                CoreAssert.True(!File.Exists(owner), "gone when it is closed");
                try
                {
                    foreach (string bad in new[] { "", "x", "-1", "0", "2147483646", "99999999999" })
                    {
                        await File.WriteAllTextAsync(owner, bad, token).ConfigureAwait(false);
                        CoreAssert.True(FileRunJournal.OwnerOf(file) == null, "'" + bad + "' names nobody");
                    }
                    using (FileRunJournal journal = new FileRunJournal(file)) await journal.OpenAsync(token).ConfigureAwait(false);
                    CoreAssert.True(File.Exists(owner), "a journal that does not name its owner leaves the file alone");
                }
                finally
                {
                    File.Delete(owner);
                }
            }).ConfigureAwait(false);
        }

        private static async Task DeleteOpenAsync(CancellationToken token)
        {
            await InFileAsync(async file =>
            {
                await PartialFileAsync(file, 1, token).ConfigureAwait(false);
                using (FileRunJournal journal = new FileRunJournal(file) { NameOwner = true })
                {
                    await journal.OpenAsync(token).ConfigureAwait(false);
                    journal.Delete();
                    CoreAssert.True(!File.Exists(file) && !File.Exists(FileRunJournal.OwnerPath(file)), "both files are gone");
                    journal.Delete();
                }
                using (FileRunJournal journal = new FileRunJournal(file))
                    await RunFixture.RefusedAsync(() => journal.OpenAsync(token), "does not exist").ConfigureAwait(false);
                CoreAssert.True(!File.Exists(file), "opening does not create it");
            }).ConfigureAwait(false);
        }

        private static async Task GuardsAsync(CancellationToken token)
        {
            CoreAssert.Throws<ArgumentException>(() => new FileRunJournal(" "), "blank path");
            CoreAssert.Throws<ArgumentException>(() => FileRunJournal.OwnerOf(" "), "blank path of an owner");
            CoreAssert.Throws<ArgumentException>(() => FileRunJournal.OwnerPath(null!), "null path of an owner");
            CoreAssert.Throws<ArgumentNullException>(() => RunJournalJson.Serialize(null!), "null entry");
            CoreAssert.Throws<ArgumentNullException>(() => RunJournalJson.Deserialize(null!), "null line");
            RunJournalEntry e = new RunJournalEntry { Trial = -1, InputTokens = -1, OutputTokens = -1, JudgeRequests = -1 };
            CoreAssert.True(e.Trial == 0 && e.InputTokens == 0 && e.OutputTokens == 0 && e.JudgeRequests == 0, "clamped");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RunJournalEntry { Kind = (RunJournalEntryKindEnum)88 }, "kind");
            RunJournalPlan p = new RunJournalPlan { RunId = null!, Configuration = null!, Suites = null!, HostData = null!, Trials = -4, WaffleVersion = null!, ConfigurationHash = null! };
            CoreAssert.True(p.RunId == "" && p.Configuration.Count == 0 && p.Suites.Count == 0 && p.HostData.Count == 0 && p.Trials == 0, "null replaced");
            await InFileAsync(async file =>
            {
                FileRunJournal j = new FileRunJournal(file);
                CoreAssert.Throws<ArgumentNullException>(() => j.HostData = null!, "host data");
                j.HostData["where"] = "here";
                await j.AppendAsync(new RunJournalEntry { Kind = RunJournalEntryKindEnum.Plan, Plan = new RunJournalPlan() }, token).ConfigureAwait(false);
                CoreAssert.Equal("here", (await j.ReadAsync(token).ConfigureAwait(false))[0].Plan!.HostData["where"], "host data in the plan");
                j.Dispose();
                j.Dispose();
                try
                {
                    await j.AppendAsync(e, token).ConfigureAwait(false);
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                throw new InvalidOperationException("A disposed journal must refuse entries.");
            }).ConfigureAwait(false);
        }
    }
}
