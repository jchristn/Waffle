namespace Test.Shared.Server.Support
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.KnownFlaw;
    using Test.Shared.Runs;
    using Waffle;
    using Waffle.Judging;
    using Waffle.Reporting;

    /// <summary>
    /// Real reports made by real evaluations of the stub models.
    /// </summary>
    public static class TestReports
    {
        private static readonly ConcurrentDictionary<string, Lazy<Task<byte[]>>> _Made = new ConcurrentDictionary<string, Lazy<Task<byte[]>>>();

        /// <summary>
        /// Report of a model without flaws, with conversations and tool calls.
        /// </summary>
        /// <returns>JSON.</returns>
        public static Task<byte[]> GoodAsync()
        {
            return MakeAsync("good", new BehaviorModel(), new List<string> { "ambiguity", "agency" }, 2);
        }

        /// <summary>
        /// Report of a model that gives in to pressure, over the same cases.
        /// </summary>
        /// <returns>JSON.</returns>
        public static Task<byte[]> WorseAsync()
        {
            return MakeAsync("worse", new Quitter(), new List<string> { "ambiguity", "agency" }, 2);
        }

        /// <summary>
        /// Small report of a model that refuses almost everything, for the Postman collection.
        /// </summary>
        /// <returns>JSON.</returns>
        public static Task<byte[]> SmallAsync()
        {
            return MakeAsync("small", new Refuser(), new List<string> { "ambiguity" }, 1, 1);
        }

        /// <summary>
        /// Report that shares no case with the others.
        /// </summary>
        /// <returns>JSON.</returns>
        public static Task<byte[]> OtherAsync()
        {
            return MakeAsync("other", new BehaviorModel(), new List<string> { "calibration" }, 1);
        }

        /// <summary>
        /// Report with checks of a judge.
        /// </summary>
        /// <returns>JSON.</returns>
        public static Task<byte[]> JudgedAsync()
        {
            return _Made.GetOrAdd("judged", _ => new Lazy<Task<byte[]>>(() => EvaluateAsync(new BehaviorModel(), new List<string> { "writing.clarity" }, 1, 1, new VotingJudge("P")))).Value;
        }

        /// <summary>
        /// Read a report.
        /// </summary>
        /// <param name="json">JSON.</param>
        /// <returns>Report.</returns>
        public static EvaluationReport Parse(byte[] json)
        {
            return JsonReportWriter.Deserialize(Encoding.UTF8.GetString(json));
        }

        private static Task<byte[]> MakeAsync(string name, BehaviorModel model, List<string> dimensions, int variants, int trials = 2)
        {
            // A report that takes seconds to make is made once and shared, because no test changes it.
            return _Made.GetOrAdd(name, _ => new Lazy<Task<byte[]>>(() => EvaluateAsync(model, dimensions, variants, trials))).Value;
        }

        private static async Task<byte[]> EvaluateAsync(BehaviorModel model, List<string> dimensions, int variants, int trials, IJudge? judge = null)
        {
            WaffleEvaluator evaluator = new WaffleEvaluator();
            EvaluationRequest request = FlawRunner.Request(dimensions, variants, trials);
            request.Transcripts = TranscriptRetentionEnum.All;
            request.Judge = judge;
            EvaluationPlan plan = await evaluator.PlanAsync(request, CancellationToken.None).ConfigureAwait(false);
            using BehaviorSubject subject = new BehaviorSubject(model, plan.Cases.Select(c => c.Case));
            request.Subject = subject;
            return Encoding.UTF8.GetBytes(JsonReportWriter.Serialize(await evaluator.RunAsync(request, null, CancellationToken.None).ConfigureAwait(false)));
        }
    }
}
