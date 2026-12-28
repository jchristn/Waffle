namespace Waffle.Benchmarks
{
    using System;

    /// <summary>
    /// Two models with the difference of their scores on both sides.
    /// </summary>
    public sealed class AgreementModelPair
    {
        private string _First = "";
        private string _Second = "";
        private double _WaffleDifference = 0;
        private double _WaffleLow = 0;
        private double _WaffleHigh = 0;
        private double _PublicDifference = 0;
        private double _PublicLow = 0;
        private double _PublicHigh = 0;
        private AgreementPairEnum _Verdict = AgreementPairEnum.Open;

        /// <summary>
        /// First model.
        /// </summary>
        public string First
        {
            get { return _First; }
            set { _First = Guard.NotNull(value); }
        }

        /// <summary>
        /// Second model.
        /// </summary>
        public string Second
        {
            get { return _Second; }
            set { _Second = Guard.NotNull(value); }
        }

        /// <summary>
        /// Score of the first less that of the second, in the dimension.
        /// </summary>
        public double WaffleDifference
        {
            get { return _WaffleDifference; }
            set { _WaffleDifference = Double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value)); }
        }

        /// <summary>
        /// Lower end of its 95% interval.
        /// </summary>
        public double WaffleLow
        {
            get { return _WaffleLow; }
            set { _WaffleLow = Double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value)); }
        }

        /// <summary>
        /// Upper end of its 95% interval.
        /// </summary>
        public double WaffleHigh
        {
            get { return _WaffleHigh; }
            set { _WaffleHigh = Double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value)); }
        }

        /// <summary>
        /// Score of the first less that of the second, in the public benchmarks.
        /// </summary>
        public double PublicDifference
        {
            get { return _PublicDifference; }
            set { _PublicDifference = Double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value)); }
        }

        /// <summary>
        /// Lower end of its 95% interval.
        /// </summary>
        public double PublicLow
        {
            get { return _PublicLow; }
            set { _PublicLow = Double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value)); }
        }

        /// <summary>
        /// Upper end of its 95% interval.
        /// </summary>
        public double PublicHigh
        {
            get { return _PublicHigh; }
            set { _PublicHigh = Double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value)); }
        }

        /// <summary>
        /// What the two differences say together.
        /// </summary>
        public AgreementPairEnum Verdict
        {
            get { return _Verdict; }
            set { _Verdict = Guard.Defined(value); }
        }
    }
}
