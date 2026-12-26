namespace Waffle.Cli.Tui.Services
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle;
    using Waffle.Judging;
    using Waffle.Reporting;

    /// <summary>
    /// Stands in for the judge of a draft while its run is estimated, so that nothing needs a key yet. It never answers.
    /// </summary>
    internal sealed class DraftJudge : IJudge
    {
        public ReportJudge Info { get; } = new ReportJudge();

        public PricingSettings? Pricing { get; }

        public long Requests
        {
            get { return 0; }
        }

        internal DraftJudge(string model, PricingSettings? pricing)
        {
            ArgumentNullException.ThrowIfNull(model);
            Info.Model = model.Trim();
            Pricing = pricing;
        }

        public Task<JudgeVerdict> EvaluateAsync(JudgeRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            throw new NotSupportedException("An estimate sends nothing.");
        }
    }
}
