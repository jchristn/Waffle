namespace Test.Shared.Packs
{
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Judging;
    using Waffle.Reporting;

    /// <summary>
    /// A judge that never gives a verdict.
    /// </summary>
    public sealed class BrokenJudge : IJudge
    {
        /// <inheritdoc />
        public ReportJudge Info { get; } = new ReportJudge { Model = "broken-judge" };

        /// <inheritdoc />
        public long Requests
        {
            get { return 0; }
        }

        /// <inheritdoc />
        public Task<JudgeVerdict> EvaluateAsync(JudgeRequest request, CancellationToken token)
        {
            throw new JudgeException("no verdict in the reply");
        }
    }
}
