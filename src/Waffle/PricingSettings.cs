namespace Waffle
{
    /// <summary>
    /// Prices for cost estimates.
    /// </summary>
    public class PricingSettings
    {
        /// <summary>
        /// USD per million input tokens, or null.
        /// </summary>
        public decimal? InputPerMillionTokens { get; set; }

        /// <summary>
        /// USD per million output tokens, or null.
        /// </summary>
        public decimal? OutputPerMillionTokens { get; set; }
    }
}
