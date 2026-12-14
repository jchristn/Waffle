namespace Test.Shared.GeneratorsText
{
    using System.Collections.Generic;

    /// <summary>
    /// Result of grading one response in a test.
    /// </summary>
    public class GradeResult
    {
        /// <summary>
        /// Share of required checks passed.
        /// </summary>
        public double Score { get; set; } = 0;

        /// <summary>
        /// Failed required checks with evidence.
        /// </summary>
        public List<string> Failed { get; set; } = new List<string>();
    }
}
