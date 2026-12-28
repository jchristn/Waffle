namespace Waffle.Benchmarks
{
    using System;

    /// <summary>
    /// A model with its two scores.
    /// </summary>
    public sealed class AgreementModel
    {
        private string _Model = "";
        private double _Waffle = 0;
        private double _Public = 0;
        private double _WaffleRank = 0;
        private double _PublicRank = 0;

        /// <summary>
        /// Name.
        /// </summary>
        public string Model
        {
            get { return _Model; }
            set { _Model = Guard.NotNull(value); }
        }

        /// <summary>
        /// Score in the dimension, 0 to 1.
        /// </summary>
        public double Waffle
        {
            get { return _Waffle; }
            set { _Waffle = Double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value)); }
        }

        /// <summary>
        /// Score in the public benchmarks, 0 to 1.
        /// </summary>
        public double Public
        {
            get { return _Public; }
            set { _Public = Double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value)); }
        }

        /// <summary>
        /// Rank by the dimension, 1 for the best. Equal scores share their mean rank.
        /// </summary>
        public double WaffleRank
        {
            get { return _WaffleRank; }
            set { _WaffleRank = Double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value)); }
        }

        /// <summary>
        /// Rank by the public benchmarks.
        /// </summary>
        public double PublicRank
        {
            get { return _PublicRank; }
            set { _PublicRank = Double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value)); }
        }
    }
}
