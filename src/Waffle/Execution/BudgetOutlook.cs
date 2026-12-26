namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using Waffle.Reporting;

    /// <summary>
    /// Compares the estimate of a plan with its limits. Thread safe (stateless).
    /// </summary>
    internal static class BudgetOutlook
    {
        // Each request sets aside the most it may use, and an estimate can be too low, so a run needs some room above it.
        private const decimal _Near = 0.8m;

        /// <summary>
        /// A warning for each cap that the estimate comes near to or passes.
        /// </summary>
        /// <param name="caps">Caps. Not null.</param>
        /// <param name="requests">Estimated requests.</param>
        /// <param name="tokens">Estimated input and output tokens.</param>
        /// <param name="cost">Estimated cost, or null without prices.</param>
        /// <returns>Warnings.</returns>
        internal static List<ReportMessage> Warnings(IEnumerable<BudgetCap> caps, long requests, long tokens, decimal? cost)
        {
            ArgumentNullException.ThrowIfNull(caps);
            List<ReportMessage> ret = new List<ReportMessage>();
            CultureInfo c = CultureInfo.InvariantCulture;
            foreach (BudgetCap cap in caps)
            {
                List<string> parts = new List<string>();
                SortedDictionary<string, string> values = new SortedDictionary<string, string>(StringComparer.Ordinal);
                bool above = false;
                if (cap.Limits.MaxTokens != null && tokens >= cap.Limits.MaxTokens.Value * _Near)
                {
                    parts.Add(tokens.ToString(c) + " of " + cap.Limits.MaxTokens.Value.ToString(c) + " tokens");
                    values["tokens"] = tokens.ToString(c);
                    values["maxTokens"] = cap.Limits.MaxTokens.Value.ToString(c);
                    above |= tokens >= cap.Limits.MaxTokens.Value;
                }
                if (cap.Limits.MaxCostUsd != null && cost != null && cost.Value >= cap.Limits.MaxCostUsd.Value * _Near)
                {
                    parts.Add("$" + cost.Value.ToString("0.######", c) + " of $" + cap.Limits.MaxCostUsd.Value.ToString("0.######", c));
                    values["costUsd"] = cost.Value.ToString("0.######", c);
                    values["maxCostUsd"] = cap.Limits.MaxCostUsd.Value.ToString("0.######", c);
                    above |= cost.Value >= cap.Limits.MaxCostUsd.Value;
                }
                if (cap.Limits.MaxRequests != null && requests > cap.Limits.MaxRequests.Value)
                {
                    parts.Add(requests.ToString(c) + " of " + cap.Limits.MaxRequests.Value.ToString(c) + " requests");
                    values["requests"] = requests.ToString(c);
                    values["maxRequests"] = cap.Limits.MaxRequests.Value.ToString(c);
                    above = true;
                }
                if (parts.Count < 1) continue;
                if (cap.Scope != null) values["scope"] = cap.Scope;
                string text = "the estimate is " + (above ? "above" : "near") + " a limit (" + String.Join(", ", parts) + (cap.Label.Length > 0 ? ", " + cap.Label : "") + "), so the run may stop before it is complete";
                ReportMessage message = new ReportMessage(ReportMessageCodes.BudgetTight, text);
                foreach (KeyValuePair<string, string> v in values) message.With(v.Key, v.Value);
                ret.Add(message);
            }
            return ret;
        }
    }
}
