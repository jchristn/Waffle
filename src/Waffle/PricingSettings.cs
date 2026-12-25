namespace Waffle
{
    using System;

    /// <summary>
    /// Prices for cost estimates.
    /// </summary>
    public class PricingSettings
    {
        private decimal? _InputPerMillionTokens = null;
        private decimal? _OutputPerMillionTokens = null;

        /// <summary>
        /// USD per million input tokens, or null.
        /// Minimum 0.
        /// </summary>
        public decimal? InputPerMillionTokens
        {
            get { return _InputPerMillionTokens; }
            set { _InputPerMillionTokens = Guard.Setting(value, 0, Decimal.MaxValue); }
        }

        /// <summary>
        /// USD per million output tokens, or null.
        /// Minimum 0.
        /// </summary>
        public decimal? OutputPerMillionTokens
        {
            get { return _OutputPerMillionTokens; }
            set { _OutputPerMillionTokens = Guard.Setting(value, 0, Decimal.MaxValue); }
        }
    }
}
