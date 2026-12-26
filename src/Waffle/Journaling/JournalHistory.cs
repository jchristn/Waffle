namespace Waffle.Journaling
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Exceptions;
    using Waffle.Judging;
    using Waffle.Performance;
    using Waffle.Reporting;

    /// <summary>
    /// What a journal says about the run so far.
    /// </summary>
    internal sealed class JournalHistory
    {
        internal RunJournalPlan Plan { get; }

        internal Dictionary<string, RunJournalEntry> Finished { get; } = new Dictionary<string, RunJournalEntry>(StringComparer.Ordinal);

        internal long InputTokens { get; private set; } = 0;

        internal long OutputTokens { get; private set; } = 0;

        internal long Requests { get; private set; } = 0;

        internal long JudgeRequests
        {
            get { return Judge.Requests; }
        }

        // What the judges used, for trials that were cut off too.
        internal JudgeMeter Judge { get; } = new JudgeMeter();

        // Requests of trials that were cut off and run again. No trial of the report has them.
        internal long CutRequests
        {
            get { return Math.Max(0, Requests - Finished.Values.Sum(e => (long)e.Result!.Requests) - RepeatedRequests); }
        }

        internal int Resumes { get; private set; } = 0;

        // Errored trials that were given another attempt, over every resume.
        internal int RepeatedTrials { get; private set; } = 0;

        // What the first attempts of those trials sent. The report counts requests by trial and would lose them.
        internal long RepeatedRequests { get; private set; } = 0;

        internal long RepeatedRetries { get; private set; } = 0;

        // Whether the last thing that happened is that errors ended the run.
        internal bool EndedByErrors { get; private set; } = false;

        // The performance step when it was complete. It is not measured again.
        internal PerformanceResult? Performance { get; private set; }

        // The last performance step that was stopped. It stands when the limits leave nothing to measure again with.
        internal PerformanceResult? PartialPerformance { get; private set; }

        // What performance steps used that have to be measured again.
        internal PerformanceUsage PerformanceUsed { get; } = new PerformanceUsage();

        // Errored trials that another attempt could change. One that ran out of its own time says something about the model.
        internal int RepeatableTrials
        {
            get { return Finished.Values.Count(Repeatable); }
        }

        internal long Answers { get; private set; } = 0;

        internal long EmptyAnswers { get; private set; } = 0;

        internal bool TokensEstimated { get; private set; } = false;

        internal string? ServedModel { get; private set; }

        internal string? ToolsUnsupportedReason { get; private set; }

        internal JournalHistory(IReadOnlyList<RunJournalEntry> entries)
        {
            ArgumentNullException.ThrowIfNull(entries);
            if (entries.Count < 1 || entries[0].Kind != RunJournalEntryKindEnum.Plan || entries[0].Plan == null) throw new WaffleConfigurationException("The journal does not start with the plan of a run.");
            Plan = entries[0].Plan!;
            foreach (RunJournalEntry e in entries.Skip(1))
            {
                switch (e.Kind)
                {
                    case RunJournalEntryKindEnum.Plan:
                        throw new WaffleConfigurationException("The journal holds more than one run.");
                    case RunJournalEntryKindEnum.Attempt:
                        Requests++;
                        InputTokens = Guard.Add(InputTokens, e.InputTokens ?? 0);
                        OutputTokens = Guard.Add(OutputTokens, e.OutputTokens ?? 0);
                        if (e.EmptyAnswer != null) Answers++;
                        if (e.EmptyAnswer == true) EmptyAnswers++;
                        TokensEstimated |= e.TokensEstimated == true;
                        ServedModel ??= e.ServedModel;
                        break;
                    case RunJournalEntryKindEnum.Trial:
                        if (e.CaseId == null || e.Result == null) throw new WaffleConfigurationException("The journal holds a trial without a case or a result.");
                        Judge.Add(e);
                        if (e.Result.Status != TrialStatusEnum.NotRun) Finished[Key(e.CaseId, e.Result.Trial)] = e;
                        break;
                    case RunJournalEntryKindEnum.Judging:
                        Judge.Add(e);
                        break;
                    case RunJournalEntryKindEnum.ToolsUnsupported:
                        ToolsUnsupportedReason ??= e.Reason;
                        break;
                    case RunJournalEntryKindEnum.Resumed:
                        Resumes++;
                        EndedByErrors = false;
                        // Decided by an earlier resume. If that one was interrupted, the trials it did not reach still run.
                        if (e.RepeatedTrials != null) RepeatErrors();
                        break;
                    case RunJournalEntryKindEnum.Ended:
                        EndedByErrors = e.EndedByErrors == true;
                        break;
                    case RunJournalEntryKindEnum.Performance:
                        if (e.Performance == null) throw new WaffleConfigurationException("The journal holds a performance step without a result.");
                        if (e.Performance.Complete) Performance = e.Performance;
                        else
                        {
                            PartialPerformance = e.Performance;
                            Used(e.Performance.Usage);
                        }
                        break;
                    default:
                        break;
                }
            }
        }

        // Forget errored trials, so that they run again. Their requests and tokens stay counted.
        internal int RepeatErrors()
        {
            List<string> keys = Finished.Where(f => Repeatable(f.Value)).Select(f => f.Key).ToList();
            foreach (string key in keys)
            {
                RepeatedRequests += Finished[key].Result!.Requests;
                RepeatedRetries += Finished[key].Result!.Retries;
                Finished.Remove(key);
            }
            RepeatedTrials += keys.Count;
            // The endpoint was in trouble, so its times say little. The step runs again with the trials.
            if (keys.Count > 0 && Performance != null)
            {
                Used(Performance.Usage);
                Performance = null;
            }
            return keys.Count;
        }

        private void Used(PerformanceUsage usage)
        {
            PerformanceUsed.Requests += usage.Requests;
            PerformanceUsed.InputTokens += usage.InputTokens;
            PerformanceUsed.OutputTokens += usage.OutputTokens;
            PerformanceUsed.Estimated |= usage.Estimated;
            if (usage.CostUsd != null) PerformanceUsed.CostUsd = (PerformanceUsed.CostUsd ?? 0) + usage.CostUsd;
        }

        private static bool Repeatable(RunJournalEntry entry)
        {
            return entry.Result!.Status == TrialStatusEnum.Error && !entry.Result.TimedOut;
        }

        internal static string Key(string caseId, int trial)
        {
            ArgumentNullException.ThrowIfNull(caseId);
            return caseId + "#" + trial.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        // Every difference that would make the finished and the new trials belong to different runs.
        internal List<string> Differences(RunJournalPlan now)
        {
            ArgumentNullException.ThrowIfNull(now);
            List<string> ret = new List<string>();
            if (Plan.WaffleVersion != now.WaffleVersion) ret.Add("Waffle version was " + Plan.WaffleVersion + " and is now " + now.WaffleVersion);
            if (Plan.Seed != now.Seed) ret.Add("seed was " + Plan.Seed + " and is now " + now.Seed);
            foreach (SuiteInfo s in Plan.Suites)
            {
                SuiteInfo? other = now.Suites.FirstOrDefault(x => x.Id == s.Id);
                if (other == null) ret.Add("suite " + s.Id + " is missing");
                else if (other.Sha256 != s.Sha256) ret.Add("suite " + s.Id + " has changed (version " + s.Version + ", now " + other.Version + ")");
            }
            foreach (SuiteInfo s in now.Suites.Where(x => !Plan.Suites.Any(y => y.Id == x.Id))) ret.Add("suite " + s.Id + " is new");
            Dictionary<string, string> before = Lines(Plan.Configuration);
            Dictionary<string, string> after = Lines(now.Configuration);
            foreach (string name in before.Keys.Union(after.Keys).OrderBy(n => n, StringComparer.Ordinal))
            {
                string? a;
                string? b;
                before.TryGetValue(name, out a);
                after.TryGetValue(name, out b);
                if (a != b) ret.Add(name + " was " + Show(a) + " and is now " + Show(b));
            }
            if (ret.Count == 0 && Plan.ConfigurationHash != now.ConfigurationHash) ret.Add("configuration hash was " + Plan.ConfigurationHash + " and is now " + now.ConfigurationHash);
            return ret;
        }

        private static Dictionary<string, string> Lines(List<string> lines)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string line in lines)
            {
                int split = line.IndexOf('=');
                if (split < 1) continue;
                string name = line.Substring(0, split);
                // The seed and the suites have their own messages.
                if (name != "seed" && name != "suite") ret[name] = line.Substring(split + 1);
            }
            return ret;
        }

        private static string Show(string? value)
        {
            return String.IsNullOrEmpty(value) ? "not set" : value;
        }
    }
}
