namespace Waffle.Performance
{
    using System;
    using Waffle.Configuration;
    using Waffle.Execution;

    /// <summary>
    /// Usage of a measurement and its limits. Thread safe.
    /// </summary>
    internal sealed class PerformanceBudget
    {
        private readonly object _Lock = new object();
        private readonly RunLimits _Limits;
        private readonly PricingSettings _Pricing;
        private long _Requests = 0;
        private long _Input = 0;
        private long _Output = 0;
        private bool _Estimated = false;

        internal PerformanceBudget(RunLimits? limits, PricingSettings pricing)
        {
            ArgumentNullException.ThrowIfNull(pricing);
            _Limits = limits ?? new RunLimits();
            _Pricing = pricing;
        }

        /// <summary>
        /// Count a request that is about to be sent.
        /// </summary>
        /// <returns>Null when it may be sent, else the limit that was reached.</returns>
        internal string? Start()
        {
            lock (_Lock)
            {
                if (_Limits.MaxRequests != null && _Requests >= _Limits.MaxRequests.Value) return "limits.maxRequests of " + PerformancePlanner.Text(_Limits.MaxRequests.Value) + " reached";
                if (_Limits.MaxTokens != null && _Input + _Output >= _Limits.MaxTokens.Value) return "limits.maxTokens of " + PerformancePlanner.Text(_Limits.MaxTokens.Value) + " reached";
                decimal? cost = Cost();
                if (_Limits.MaxCostUsd != null && cost != null && cost.Value >= _Limits.MaxCostUsd.Value)
                    return "limits.maxCostUsd of " + _Limits.MaxCostUsd.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) + " reached";
                _Requests++;
                return null;
            }
        }

        internal void Add(PerformanceSample sample)
        {
            ArgumentNullException.ThrowIfNull(sample);
            lock (_Lock)
            {
                _Input += sample.InputTokens ?? 0;
                _Output += sample.OutputTokens ?? 0;
                if (sample.InputTokensSource == TokenCountSourceEnum.Estimated || sample.OutputTokensSource == TokenCountSourceEnum.Estimated) _Estimated = true;
            }
        }

        internal PerformanceUsage Usage()
        {
            lock (_Lock) return new PerformanceUsage { Requests = _Requests, InputTokens = _Input, OutputTokens = _Output, Estimated = _Estimated, CostUsd = Cost() };
        }

        private decimal? Cost()
        {
            return RunBudget.Cost(_Input, _Output, _Pricing.InputPerMillionTokens, _Pricing.OutputPerMillionTokens);
        }
    }
}
