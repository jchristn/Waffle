namespace Waffle.Benchmarks
{
    using System.Collections.Generic;

    /// <summary>
    /// A dimension beside public benchmarks, for one part of the models.
    /// </summary>
    public sealed class AgreementComparison
    {
        private string _Dimension = "";
        private List<string> _Benchmarks = new List<string>();
        private AgreementPartEnum _Part = AgreementPartEnum.All;
        private int _Cases = 0;
        private int _Templates = 0;
        private int _Items = 0;
        private List<AgreementModel> _Models = new List<AgreementModel>();
        private AgreementCorrelation? _Spearman = null;
        private AgreementCorrelation? _Kendall = null;
        private List<AgreementModelPair> _Pairs = new List<AgreementModelPair>();
        private AgreementVerdictEnum _Verdict = AgreementVerdictEnum.Undecided;

        /// <summary>
        /// Dimension of Waffle.
        /// </summary>
        public string Dimension
        {
            get { return _Dimension; }
            set { _Dimension = Guard.NotNull(value); }
        }

        /// <summary>
        /// Public benchmarks. Their mean is the public score.
        /// </summary>
        public List<string> Benchmarks
        {
            get { return _Benchmarks; }
            set { _Benchmarks = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Models that take part.
        /// </summary>
        public AgreementPartEnum Part
        {
            get { return _Part; }
            set { _Part = Guard.Defined(value); }
        }

        /// <summary>
        /// Whether this is one benchmark of several that belong to the dimension.
        /// </summary>
        public bool Secondary { get; set; } = false;

        /// <summary>
        /// Cases of the dimension that all models have.
        /// </summary>
        public int Cases
        {
            get { return _Cases; }
            set { _Cases = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Templates of these cases.
        /// </summary>
        public int Templates
        {
            get { return _Templates; }
            set { _Templates = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Items of the benchmarks that all models have.
        /// </summary>
        public int Items
        {
            get { return _Items; }
            set { _Items = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Models, those with the largest distance between their ranks first.
        /// </summary>
        public List<AgreementModel> Models
        {
            get { return _Models; }
            set { _Models = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Rank correlation of Spearman, or null with fewer than five models.
        /// </summary>
        public AgreementCorrelation? Spearman
        {
            get { return _Spearman; }
            set { _Spearman = value; }
        }

        /// <summary>
        /// Rank correlation tau-b of Kendall, or null with fewer than five models.
        /// </summary>
        public AgreementCorrelation? Kendall
        {
            get { return _Kendall; }
            set { _Kendall = value; }
        }

        /// <summary>
        /// Every two models.
        /// </summary>
        public List<AgreementModelPair> Pairs
        {
            get { return _Pairs; }
            set { _Pairs = Guard.NoNulls(value); }
        }

        /// <summary>
        /// What it says. Only the confirmation part supports a claim.
        /// </summary>
        public AgreementVerdictEnum Verdict
        {
            get { return _Verdict; }
            set { _Verdict = Guard.Defined(value); }
        }
    }
}
