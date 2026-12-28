namespace Waffle.Benchmarks
{
    using System.Collections.Generic;

    /// <summary>
    /// Dimensions of Waffle beside public benchmarks.
    /// </summary>
    public sealed class AgreementResult
    {
        private List<AgreementComparison> _Comparisons = new List<AgreementComparison>();
        private List<string> _Notes = new List<string>();

        /// <summary>
        /// Comparisons, by dimension and part.
        /// </summary>
        public List<AgreementComparison> Comparisons
        {
            get { return _Comparisons; }
            set { _Comparisons = Guard.NoNulls(value); }
        }

        /// <summary>
        /// What was left out, and why.
        /// </summary>
        public List<string> Notes
        {
            get { return _Notes; }
            set { _Notes = Guard.NoNulls(value); }
        }
    }
}
