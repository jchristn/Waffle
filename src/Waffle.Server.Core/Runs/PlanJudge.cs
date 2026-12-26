namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle;
    using Waffle.Judging;
    using Waffle.Reporting;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// Stands in for a judge while a run is planned, so that rubric cases count and the judge has its prices. It never answers.
    /// </summary>
    internal sealed class PlanJudge : IJudge
    {
        public ReportJudge Info { get; } = new ReportJudge();

        public PricingSettings? Pricing { get; }

        public long Requests
        {
            get { return 0; }
        }

        internal PlanJudge(Subject? subject)
        {
            Info.Model = subject?.Model ?? "";
            Pricing = new PricingSettings { InputPerMillionTokens = subject?.InputPricePerMillionTokens, OutputPerMillionTokens = subject?.OutputPricePerMillionTokens };
        }

        public Task<JudgeVerdict> EvaluateAsync(JudgeRequest request, CancellationToken token)
        {
            Require.NotNull(request, nameof(request));
            throw new NotSupportedException("A plan sends nothing.");
        }
    }
}
