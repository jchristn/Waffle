namespace Waffle.Suites
{
    using System.Collections.Generic;

    /// <summary>
    /// Result of validating suites.
    /// </summary>
    public class SuiteValidationResult
    {
        /// <summary>
        /// True when no errors were found.
        /// </summary>
        public bool Valid { get; set; } = true;

        /// <summary>
        /// Suites checked.
        /// </summary>
        public int Suites { get; set; } = 0;

        /// <summary>
        /// Templates checked.
        /// </summary>
        public int Templates { get; set; } = 0;

        /// <summary>
        /// Cases generated and self-tested.
        /// </summary>
        public int Cases { get; set; } = 0;

        /// <summary>
        /// Errors, each naming the file and template.
        /// </summary>
        public List<string> Errors { get; set; } = new List<string>();

        /// <summary>
        /// Warnings.
        /// </summary>
        public List<string> Warnings { get; set; } = new List<string>();
    }
}
