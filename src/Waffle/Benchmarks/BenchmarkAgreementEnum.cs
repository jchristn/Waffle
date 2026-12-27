namespace Waffle.Benchmarks
{
    /// <summary>
    /// Whether a measured score agrees with a published one.
    /// </summary>
    public enum BenchmarkAgreementEnum
    {
        /// <summary>
        /// The result is incomplete, was measured with other settings, or lacks the metric.
        /// </summary>
        NotComparable,

        /// <summary>
        /// The published score is inside the measured 95% interval widened by two points.
        /// </summary>
        Agrees,

        /// <summary>
        /// The published score is outside.
        /// </summary>
        Deviates
    }
}
