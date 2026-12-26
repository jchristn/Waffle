namespace Waffle.Judging
{
    using System;
    using Waffle.Execution;
    using Waffle.Hosting;
    using Waffle.Journaling;
    using Waffle.Packs;
    using Waffle.Reporting;

    /// <summary>
    /// Adds up what judges used. The tokens stay null until a request was measured, and the cost is null when a measured request
    /// had no price, because a part that is unknown is not free. Thread safe.
    /// </summary>
    internal sealed class JudgeMeter
    {
        private readonly object _Lock = new object();
        private long _Requests = 0;
        private long? _InputTokens = null;
        private long? _OutputTokens = null;
        private decimal? _CostUsd = null;
        private bool _Unpriced = false;
        private bool _Estimated = false;

        internal long Requests
        {
            get { lock (_Lock) return _Requests; }
        }

        internal long? InputTokens
        {
            get { lock (_Lock) return _InputTokens; }
        }

        internal long? OutputTokens
        {
            get { lock (_Lock) return _OutputTokens; }
        }

        internal decimal? CostUsd
        {
            get { lock (_Lock) return _Unpriced ? null : _CostUsd; }
        }

        // The cost of the requests that had a price.
        internal decimal KnownCostUsd
        {
            get { lock (_Lock) return _CostUsd ?? 0; }
        }

        internal bool Estimated
        {
            get { lock (_Lock) return _Estimated; }
        }

        internal void Add(AttemptMeasurement attempt)
        {
            ArgumentNullException.ThrowIfNull(attempt);
            Add(1, attempt.InputTokens, attempt.OutputTokens, attempt.CostUsd, attempt.TokensEstimated);
        }

        internal void Add(RunJournalEntry entry)
        {
            ArgumentNullException.ThrowIfNull(entry);
            Add(entry.JudgeRequests ?? 0, entry.JudgeInputTokens, entry.JudgeOutputTokens, entry.JudgeCostUsd, entry.JudgeTokensEstimated == true);
        }

        internal void Add(TaskResult task)
        {
            ArgumentNullException.ThrowIfNull(task);
            Add(task.JudgeRequests, task.JudgeInputTokens, task.JudgeOutputTokens, task.JudgeCostUsd, task.JudgeTokensEstimated);
        }

        internal void WriteTo(UsageSummary usage)
        {
            ArgumentNullException.ThrowIfNull(usage);
            lock (_Lock)
            {
                usage.JudgeInputTokens = _InputTokens;
                usage.JudgeOutputTokens = _OutputTokens;
                usage.JudgeCostUsd = _Unpriced ? null : _CostUsd;
                usage.JudgeTokensEstimated = _Estimated;
            }
        }

        internal void WriteTo(TaskResult task)
        {
            ArgumentNullException.ThrowIfNull(task);
            lock (_Lock)
            {
                task.JudgeRequests = (int)Math.Min(_Requests, Int32.MaxValue);
                task.JudgeInputTokens = _InputTokens;
                task.JudgeOutputTokens = _OutputTokens;
                task.JudgeCostUsd = _Unpriced ? null : _CostUsd;
                task.JudgeTokensEstimated = _Estimated;
            }
        }

        internal void WriteTo(PackEvaluation packs)
        {
            ArgumentNullException.ThrowIfNull(packs);
            lock (_Lock)
            {
                packs.JudgeRequests = _Requests;
                packs.JudgeInputTokens = _InputTokens;
                packs.JudgeOutputTokens = _OutputTokens;
                packs.JudgeCostUsd = _Unpriced ? null : _CostUsd;
                packs.JudgeTokensEstimated = _Estimated;
            }
        }

        private void Add(long requests, long? input, long? output, decimal? cost, bool estimated)
        {
            lock (_Lock)
            {
                _Requests = Guard.Add(_Requests, Guard.AtLeastZero(requests));
                _InputTokens = Sum(_InputTokens, input);
                _OutputTokens = Sum(_OutputTokens, output);
                _Estimated |= estimated;
                if (cost != null) _CostUsd = Guard.Add(_CostUsd ?? 0, Guard.AtLeastZero(cost)!.Value);
                else if ((input ?? 0) > 0 || (output ?? 0) > 0) _Unpriced = true;
            }
        }

        private static long? Sum(long? a, long? b)
        {
            return b == null ? a : Guard.Add(a ?? 0, Guard.AtLeastZero(b.Value));
        }
    }
}
