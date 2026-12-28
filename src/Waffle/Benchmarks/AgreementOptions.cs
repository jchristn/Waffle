namespace Waffle.Benchmarks
{
    using System.Collections.Generic;

    /// <summary>
    /// Settings of a comparison of dimensions with public benchmarks.
    /// </summary>
    public sealed class AgreementOptions
    {
        private List<string> _Development = new List<string>();
        private int _Resamples = 10000;

        /// <summary>
        /// Models that belong to the development part: a name, or a name, an equals sign and a dimension when it holds only there.
        /// </summary>
        public List<string> Development
        {
            get { return _Development; }
            set { _Development = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Resamples of the intervals, 100 to 100,000.
        /// </summary>
        public int Resamples
        {
            get { return _Resamples; }
            set { _Resamples = Guard.Setting(value, 100, 100000); }
        }

        /// <summary>
        /// Seed of the resamples. Any value is valid.
        /// </summary>
        public long Seed { get; set; } = 20260601;
    }
}
