namespace Waffle.Hosting
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// The most that a request is expected to use, for a token budget.
    /// </summary>
    public class TokenBudgetRequest
    {
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private decimal? _CostUsd = null;
        private RequestPurposeEnum _Purpose = RequestPurposeEnum.Subject;
        private IReadOnlyDictionary<string, string> _Labels = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Estimated input tokens.
        /// Default 0, minimum 0.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Negative.</exception>
        public long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Guard.Range((long?)value, 0, Int64.MaxValue)!.Value; }
        }

        /// <summary>
        /// The request's maximum output, or an estimate when it has none.
        /// Default 0, minimum 0.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Negative.</exception>
        public long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Guard.Range((long?)value, 0, Int64.MaxValue)!.Value; }
        }

        /// <summary>
        /// Cost of these tokens at the evaluator's prices, or null (the default) when it has none.
        /// Minimum 0.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Negative.</exception>
        public decimal? CostUsd
        {
            get { return _CostUsd; }
            set
            {
                if (value != null) ArgumentOutOfRangeException.ThrowIfNegative(value.Value, nameof(CostUsd));
                _CostUsd = value;
            }
        }

        /// <summary>
        /// Purpose. Default Subject.
        /// </summary>
        public RequestPurposeEnum Purpose
        {
            get { return _Purpose; }
            set { _Purpose = Guard.Defined(value); }
        }

        /// <summary>
        /// Run id, or null.
        /// </summary>
        public string? RunId { get; set; }

        /// <summary>
        /// Labels of the evaluation request.
        /// Not null.
        /// </summary>
        public IReadOnlyDictionary<string, string> Labels
        {
            get { return _Labels; }
            set { _Labels = Guard.NotNull(value); }
        }
    }
}
