namespace Test.Shared.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Judging;
    using Waffle.Reporting;

    /// <summary>
    /// A judge that gives scripted votes: P passes, F fails, E is an error. The vote number picks the letter.
    /// </summary>
    public sealed class VotingJudge : IJudge
    {
        private readonly string _Votes;
        private long _Requests = 0;

        /// <inheritdoc />
        public ReportJudge Info { get; }

        /// <inheritdoc />
        public long Requests
        {
            get { return Interlocked.Read(ref _Requests); }
        }

        /// <summary>
        /// Requests received.
        /// </summary>
        public List<JudgeRequest> Received { get; } = new List<JudgeRequest>();

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="votes">Letters P, F and E.</param>
        /// <param name="model">Model name.</param>
        /// <param name="kappa">Kappa, or null.</param>
        public VotingJudge(string votes, string model = "voter", double? kappa = null)
        {
            _Votes = votes;
            Info = new ReportJudge { Model = model, Kappa = kappa };
        }

        /// <inheritdoc />
        public Task<JudgeVerdict> EvaluateAsync(JudgeRequest request, CancellationToken token)
        {
            Interlocked.Increment(ref _Requests);
            lock (Received) Received.Add(request);
            char vote = _Votes[request.Vote % _Votes.Length];
            if (vote == 'E') throw new JudgeException("no verdict " + request.Vote);
            return Task.FromResult(new JudgeVerdict { Passed = vote == 'P', Evidence = vote + "-evidence-" + request.Vote });
        }
    }
}
