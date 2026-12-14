namespace Waffle.Reporting
{
    /// <summary>
    /// One point of a capacity curve.
    /// </summary>
    public class CurvePoint
    {
        /// <summary>
        /// Parameter value, for example the rule count.
        /// </summary>
        public double X { get; set; } = 0;

        /// <summary>
        /// Mean trial score at this value.
        /// </summary>
        public double Compliance { get; set; } = 0;

        /// <summary>
        /// Graded trials at this value.
        /// </summary>
        public int Trials { get; set; } = 0;

        /// <summary>
        /// Trials that passed every check.
        /// </summary>
        public int FullyCompliant { get; set; } = 0;
    }
}
