namespace Test.Shared.Grading
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Judging;
    using Waffle.Reporting;

    /// <summary>
    /// A scripted judge: passes when the response contains PassWhen.
    /// </summary>
    public class FakeJudge : IJudge
    {
        private long _Requests = 0;

        /// <inheritdoc />
        public ReportJudge Info { get; } = new ReportJudge { Model = "fake-judge" };

        /// <inheritdoc />
        public long Requests
        {
            get { return Interlocked.Read(ref _Requests); }
        }

        /// <summary>
        /// Substring that makes a verdict pass.
        /// </summary>
        public string PassWhen { get; set; } = "good";

        /// <summary>
        /// Requests received.
        /// </summary>
        public List<JudgeRequest> Received { get; } = new List<JudgeRequest>();

        /// <inheritdoc />
        public Task<JudgeVerdict> EvaluateAsync(JudgeRequest request, CancellationToken token)
        {
            Interlocked.Increment(ref _Requests);
            lock (Received) Received.Add(request);
            bool pass = request.Response.IndexOf(PassWhen, StringComparison.OrdinalIgnoreCase) >= 0;
            return Task.FromResult(new JudgeVerdict { Passed = pass, Evidence = pass ? "contains " + PassWhen : "missing " + PassWhen });
        }
    }
}
