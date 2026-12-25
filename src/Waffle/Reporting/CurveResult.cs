namespace Waffle.Reporting
{
    using System.Collections.Generic;

    /// <summary>
    /// A curve over a numeric parameter, with the knee.
    /// </summary>
    public class CurveResult
    {
        private string _Parameter = "";
        private List<CurvePoint> _Points = new List<CurvePoint>();
        private double _Threshold = 0.9;

        /// <summary>
        /// Parameter name, for example rules.
        /// </summary>
        public string Parameter
        {
            get { return _Parameter; }
            set { _Parameter = value ?? ""; }
        }

        /// <summary>
        /// Points in ascending order.
        /// </summary>
        public List<CurvePoint> Points
        {
            get { return _Points; }
            set { _Points = value ?? new List<CurvePoint>(); }
        }

        /// <summary>
        /// First value where compliance drops below the threshold, or null.
        /// Any value is valid.
        /// </summary>
        public double? Knee { get; set; }

        /// <summary>
        /// Threshold used for the knee.
        /// </summary>
        public double Threshold
        {
            get { return _Threshold; }
            set { _Threshold = Guard.Fraction(value); }
        }
    }
}
