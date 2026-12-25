namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Judging;
    using Waffle.Reporting;

    /// <summary>
    /// Stands in for a judge while a run is planned, so that rubric cases count. It never answers.
    /// </summary>
    internal sealed class PlanJudge : IJudge
    {
        public ReportJudge Info { get; } = new ReportJudge();

        public long Requests
        {
            get { return 0; }
        }

        public Task<JudgeVerdict> EvaluateAsync(JudgeRequest request, CancellationToken token)
        {
            Require.NotNull(request, nameof(request));
            throw new NotSupportedException("A plan sends nothing.");
        }
    }
}
