namespace Waffle.Judging
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Hosting;
    using Waffle.Graders;
    using Waffle.Telemetry;

    /// <summary>
    /// Asks a judge for one or more independent verdicts on a check and combines them. Thread safe once configured, provided
    /// the judge is.
    /// </summary>
    public class JudgePanel
    {
        private int _Votes = 1;
        private string _VotePolicy = "majority";

        internal PhaseMeter? Meter { get; set; }

        // Creates the room of one vote in the limits of the run, or null when they do not count the judge.
        internal Func<JudgeAllowance>? Allowances { get; set; }

        /// <summary>
        /// Judge, or null when judged checks are not graded.
        /// </summary>
        public IJudge? Judge { get; set; }

        /// <summary>
        /// Verdicts per check, an odd number. Default 1, which behaves as a single judge call.
        /// Minimum 1, maximum 15.
        /// </summary>
        public int Votes
        {
            get { return _Votes; }
            set { _Votes = (int)RunSettingCatalog.Checked("votes", value)!; }
        }

        /// <summary>
        /// majority (the default): the verdict that more than half of the votes give. unanimous: pass only when every vote
        /// passes, fail as soon as one fails.
        /// </summary>
        public string VotePolicy
        {
            get { return _VotePolicy; }
            set { _VotePolicy = (string)RunSettingCatalog.Checked("votePolicy", Guard.NotNull(value))!; }
        }

        /// <summary>
        /// How the judge sends its requests, or null (the default) for its own options.
        /// </summary>
        public RequestPolicy? Policy { get; set; }

        /// <summary>
        /// Context of the trial that is judged, or null (the default).
        /// </summary>
        public RequestContext? Origin { get; set; }

        /// <summary>
        /// Called with the measurement of each judge attempt, or null.
        /// </summary>
        public Action<AttemptMeasurement>? AttemptEnded { get; set; }

        /// <summary>
        /// Grade one check.
        /// </summary>
        /// <param name="spec">Check. Not null.</param>
        /// <param name="graderType">Grader type for the result. Not null.</param>
        /// <param name="criterion">Criterion. Not null.</param>
        /// <param name="context">What the subject was asked. Not null.</param>
        /// <param name="response">Response to judge. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The result. Not graded when the judge failed too often for a verdict. With more than one vote it lists
        /// every vote and the agreement.</returns>
        /// <exception cref="InvalidOperationException">Judge is null.</exception>
        /// <exception cref="JudgeLimitException">A limit of the run left no room for the judge.</exception>
        public async Task<CheckResult> GradeAsync(Cases.CheckSpec spec, string graderType, string criterion, string context, string response, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(spec);
            ArgumentNullException.ThrowIfNull(graderType);
            ArgumentNullException.ThrowIfNull(criterion);
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(response);
            if (Judge == null) throw new InvalidOperationException("The panel has no judge.");
            List<JudgeVote> votes = new List<JudgeVote>();
            for (int i = 0; i < Votes; i++)
            {
                token.ThrowIfCancellationRequested();
                JudgeRequest request = new JudgeRequest { Criterion = criterion, Context = context, Response = response, Vote = i, Policy = Policy, Origin = Origin, AttemptEnded = AttemptEnded };
                try
                {
                    JudgeVerdict v = await VoteRecorder.EvaluateAsync(Judge, request, spec.Id, Meter, Allowances, token).ConfigureAwait(false);
                    votes.Add(new JudgeVote { Passed = v.Passed, Evidence = v.Evidence });
                }
                catch (JudgeException ex)
                {
                    votes.Add(new JudgeVote { Error = ex.Message });
                }
            }

            bool? verdict = Decide(votes, VotePolicy);
            CheckResult result;
            if (verdict != null)
            {
                result = CheckResults.Make(spec, verdict.Value, graderType, votes.First(v => v.Passed == verdict).Evidence);
            }
            else
            {
                string error = votes.First(v => v.Error != null).Error!;
                int failed = votes.Count(v => v.Error != null);
                result = CheckResults.NotGraded(spec, graderType, Votes == 1 ? "judge error: " + error
                    : "judge error: " + failed.ToString(CultureInfo.InvariantCulture) + " of " + Votes.ToString(CultureInfo.InvariantCulture) + " votes failed, too many for a verdict: " + error);
            }
            result.Judged = true;
            if (Votes > 1)
            {
                result.Votes = votes;
                result.VoteAgreement = Agreement(votes);
            }
            return result;
        }

        /// <summary>
        /// Combine votes. A failed vote counts for neither side.
        /// </summary>
        /// <param name="votes">Votes, at least one. Not null.</param>
        /// <param name="policy">majority or unanimous. Not null.</param>
        /// <returns>The verdict, or null when failed votes leave it open.</returns>
        public static bool? Decide(IReadOnlyList<JudgeVote> votes, string policy)
        {
            Guard.NoNulls(votes, nameof(votes));
            ArgumentNullException.ThrowIfNull(policy);
            int passed = votes.Count(v => v.Passed == true);
            int failed = votes.Count(v => v.Passed == false);
            if (String.Equals(policy, "unanimous", StringComparison.Ordinal))
            {
                if (failed > 0) return false;
                return passed > 0 && passed == votes.Count ? true : null;
            }
            if (passed * 2 > votes.Count) return true;
            return failed * 2 > votes.Count ? false : null;
        }

        /// <summary>
        /// Share of the verdicts given that are on the larger side: 1 when all agree, just above 0.5 when the judge is split.
        /// </summary>
        /// <param name="votes">Votes. Not null.</param>
        /// <returns>0.5 to 1, or null when no vote gave a verdict.</returns>
        public static double? Agreement(IReadOnlyList<JudgeVote> votes)
        {
            Guard.NoNulls(votes, nameof(votes));
            int passed = votes.Count(v => v.Passed == true);
            int failed = votes.Count(v => v.Passed == false);
            return passed + failed == 0 ? null : Math.Max(passed, failed) / (double)(passed + failed);
        }
    }
}
