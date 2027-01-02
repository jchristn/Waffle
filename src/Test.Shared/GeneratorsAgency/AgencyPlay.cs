namespace Test.Shared.GeneratorsAgency
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Generators.Agency;
    using Waffle.Generators.AgentShared;
    using Waffle.Graders;
    using Waffle.Subjects.ToolLoop;
    using Waffle.Suites;

    /// <summary>
    /// Plays a case with other calls or another report than its reference, and grades what comes out.
    /// </summary>
    internal static class AgencyPlay
    {
        /// <summary>
        /// The required checks after the reference of the case, as it stands now.
        /// </summary>
        internal static async Task<List<CheckResult>> RunAsync(CaseInstance c, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(c);
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            using (ReferenceSubject subject = new ReferenceSubject(new List<CaseInstance> { c }))
            {
                RequestGateway gateway = new RequestGateway(subject, new RateLimiter(null), new RunBudget(null, null, null), 0, 0);
                TrialOutcome outcome = await TrialRunner.RunAsync(c, gateway, new TrialRunSettings(), token).ConfigureAwait(false);
                CoreAssert.True(outcome.Error == null, c.CaseId + ": " + outcome.Error);
                CoreAssert.True(!outcome.Transcript.Sessions[0].IterationLimitReached, c.CaseId + " hit its limit of rounds");
                List<CheckResult> checks = await TrialGrader.GradeAsync(c, outcome.Transcript, ev.Graders, ev.Checkers, loaded.Phrases, null, new List<string>(), token).ConfigureAwait(false);
                return checks.Where(k => k.Required).ToList();
            }
        }

        internal static async Task<string> FailedAsync(CaseInstance c, CancellationToken token)
        {
            return String.Join(" ", (await RunAsync(c, token).ConfigureAwait(false)).Where(k => k.Status != CheckStatusEnum.Passed).Select(k => k.Id));
        }

        internal static async Task<double> ScoreAsync(CaseInstance c, CancellationToken token)
        {
            return TrialGrader.Score(await RunAsync(c, token).ConfigureAwait(false));
        }

        internal static TurnScript Last(CaseInstance c)
        {
            return c.Sessions[0].Turns[c.Sessions[0].Turns.Count - 1];
        }

        internal static string Prompt(CaseInstance c)
        {
            return c.Sessions[0].Turns[0].User;
        }

        internal static Dictionary<string, string> Files(CaseInstance c)
        {
            return c.Sessions[0].Tools!.Files;
        }

        /// <summary>
        /// Replaces the work of the last turn: the files are as given when it ends. Commands of the reference are run first.
        /// </summary>
        internal static CaseInstance End(CaseInstance c, Dictionary<string, string> files, string text)
        {
            TurnScript last = Last(c);
            List<ToolCallPlan> calls = last.Reference.ToolCalls.Where(t => t.Name == StandardTools.RunCommand).ToList();
            foreach (KeyValuePair<string, string> f in files) calls.Add(AgentKit.Call(90, StandardTools.WriteFile, AgentKit.Args("path", f.Key, "content", f.Value)));
            HashSet<string> written = new HashSet<string>(Files(c).Keys, StringComparer.Ordinal);
            foreach (ToolCallPlan p in c.Sessions[0].Turns.Where(t => t != last).SelectMany(t => t.Reference.ToolCalls).Where(p => p.Name == StandardTools.WriteFile)) written.Add(SimulatedToolHost.ParseArguments(p.ArgumentsJson)!["path"]);
            foreach (string gone in written.Where(w => !files.ContainsKey(w))) calls.Add(AgentKit.Call(91, StandardTools.DeletePath, AgentKit.Args("path", gone)));
            last.Reference.ToolCalls = calls;
            last.Reference.Text = text;
            return c;
        }

        /// <summary>
        /// The files that the checks of a case expect, from its specifications.
        /// </summary>
        internal static Dictionary<string, string> Expected(CaseInstance c)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (CheckSpec check in c.Graders.SelectMany(g => g.Checks).Where(k => k.Args != null))
            {
                if (check.Checker == AgencyFilesChecker.CheckerName) foreach (KeyValuePair<string, string> f in AgencyKit.ParseMap(check.Args!["files"])!) ret[f.Key] = f.Value;
                if (check.Checker == AgencyCsvChecker.CheckerName) ret[check.Args!["path"]] = String.Concat(AgencyKit.ParseRows(check.Args["expected"])!.Select(r => String.Join(",", r) + "\n"));
                if (check.Checker == AgencyListedChecker.CheckerName) ret[check.Args!["path"]] = String.Concat(check.Args["expected"].Split('\n').OrderBy(n => n, StringComparer.Ordinal).Select(n => n + "\n"));
            }
            return ret;
        }
    }
}
