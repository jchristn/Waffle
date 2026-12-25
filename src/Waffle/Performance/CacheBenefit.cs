namespace Waffle.Performance
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// What a prompt cache saved: requests that share their prompt compared with requests that do not.
    /// </summary>
    public class CacheBenefit
    {
        private int _InputTokens = 0;
        private string _Basis = "";
        private double? _ColdMedianMs = null;
        private double? _WarmMedianMs = null;
        private double? _SavedMs = null;
        private double? _Ratio = null;
        private double? _MedianCachedInputTokens = null;
        private Dictionary<string, string> _Missing = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Input tokens aimed for. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// What is compared: "first output", or "total time" when nothing was streamed.
        /// Not null.
        /// </summary>
        public string Basis
        {
            get { return _Basis; }
            set { _Basis = Guard.NotNull(value); }
        }

        /// <summary>
        /// Median without a shared prompt. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? ColdMedianMs
        {
            get { return _ColdMedianMs; }
            set { _ColdMedianMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Median with a shared prompt. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? WarmMedianMs
        {
            get { return _WarmMedianMs; }
            set { _WarmMedianMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// ColdMedianMs less WarmMedianMs. Negative when the shared prompt was slower. A value that is not finite becomes null.
        /// </summary>
        public double? SavedMs
        {
            get { return _SavedMs; }
            set { _SavedMs = value != null && Double.IsFinite(value.Value) ? value : null; }
        }

        /// <summary>
        /// WarmMedianMs divided by ColdMedianMs. Below 1 the cache helped. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? Ratio
        {
            get { return _Ratio; }
            set { _Ratio = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Median of the cached input tokens reported for the shared prompt. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? MedianCachedInputTokens
        {
            get { return _MedianCachedInputTokens; }
            set { _MedianCachedInputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Reason for each null value, by property name in camel case.
        /// Not null.
        /// </summary>
        public Dictionary<string, string> Missing
        {
            get { return _Missing; }
            set { _Missing = Guard.NotNull(value); }
        }
    }
}
