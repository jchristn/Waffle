namespace Waffle.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Configuration;
    using Waffle.Execution;
    using Waffle.Hosting;
    using Waffle.Subjects;

    /// <summary>
    /// Usage of a measurement and its limits. Thread safe.
    /// </summary>
    internal sealed class PerformanceBudget
    {
        private readonly object _Lock = new object();
        private readonly RunLimits _Limits;
        private readonly RunBudget _Budget;
        private bool _Estimated = false;

        internal PerformanceBudget(RunLimits? limits, PricingSettings pricing, ITokenBudget? shared, TokenBudgetRequest ask)
        {
            ArgumentNullException.ThrowIfNull(pricing);
            ArgumentNullException.ThrowIfNull(ask);
            _Limits = limits ?? new RunLimits();
            _Budget = new RunBudget(new List<BudgetCap> { new BudgetCap("", _Limits) }, pricing, shared, ask);
        }

        /// <summary>
        /// Count a request that is about to be sent and set aside what it may use.
        /// </summary>
        /// <returns>The reservation, or null when a limit leaves no room.</returns>
        internal Task<BudgetReservation?> StartAsync(SubjectRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            return _Budget.ReserveAsync(RequestGateway.EstimateTokens(request), request.Sampling.MaxTokens, false, token);
        }

        /// <summary>
        /// The limit that stopped the measurement.
        /// </summary>
        internal string Limit()
        {
            string? limit = _Budget.TrippedLimit;
            if (limit == "shared") return _Budget.Describe();
            string value = limit == "maxRequests" ? PerformancePlanner.Text(_Limits.MaxRequests ?? 0)
                : limit == "maxTokens" ? PerformancePlanner.Text(_Limits.MaxTokens ?? 0)
                : (_Limits.MaxCostUsd ?? 0).ToString(System.Globalization.CultureInfo.InvariantCulture);
            return "limits." + limit + " of " + value + " reached" + (_Budget.Refusal == null ? "" : ": " + _Budget.Refusal);
        }

        /// <summary>
        /// The numbers of Limit by name.
        /// </summary>
        internal Dictionary<string, string> Values()
        {
            return _Budget.DescribeValues();
        }

        /// <summary>
        /// The limits that stopped the measurement, each with what was used of it.
        /// </summary>
        internal SortedDictionary<string, string> Reached()
        {
            return _Budget.Reached();
        }

        internal Dictionary<string, string> Details(string used)
        {
            return _Budget.Details(used);
        }

        internal void Settle(BudgetReservation room, PerformanceSample sample)
        {
            ArgumentNullException.ThrowIfNull(room);
            ArgumentNullException.ThrowIfNull(sample);
            room.Settle(sample.InputTokens ?? 0, sample.OutputTokens ?? 0);
            if (sample.InputTokensSource != TokenCountSourceEnum.Estimated && sample.OutputTokensSource != TokenCountSourceEnum.Estimated) return;
            lock (_Lock) _Estimated = true;
        }

        internal PerformanceUsage Usage()
        {
            lock (_Lock) return new PerformanceUsage { Requests = _Budget.Requests, InputTokens = _Budget.InputTokens, OutputTokens = _Budget.OutputTokens, Estimated = _Estimated, CostUsd = _Budget.CostUsd };
        }
    }
}
