namespace Waffle.Reporting
{
    using System.Collections.Generic;

    /// <summary>
    /// A curve over a numeric parameter, with the knee.
    /// </summary>
    public class CurveResult
    {
        /// <summary>
        /// Parameter name, for example rules.
        /// </summary>
        public string Parameter { get; set; } = "";

        /// <summary>
        /// Points in ascending order.
        /// </summary>
        public List<CurvePoint> Points { get; set; } = new List<CurvePoint>();

        /// <summary>
        /// First value where compliance drops below the threshold, or null.
        /// </summary>
        public double? Knee { get; set; }

        /// <summary>
        /// Threshold used for the knee.
        /// </summary>
        public double Threshold { get; set; } = 0.9;
    }
}
