namespace Waffle.Cases
{
    using System.Collections.Generic;

    /// <summary>
    /// Cases generated for a run, with notes about dimensions that could not reach their case targets.
    /// </summary>
    public class CaseGeneration
    {
        /// <summary>
        /// Cases in suite and template order, variants ascending.
        /// </summary>
        public List<CaseInstance> Cases { get; set; } = new List<CaseInstance>();

        /// <summary>
        /// One line per dimension or sub-dimension below its target.
        /// </summary>
        public List<string> Warnings { get; set; } = new List<string>();

        /// <summary>
        /// Variants generated per template id.
        /// </summary>
        public Dictionary<string, int> VariantsPerTemplate { get; set; } = new Dictionary<string, int>();

        /// <summary>
        /// Repeated cases skipped per template id.
        /// </summary>
        public Dictionary<string, int> RepeatsSkipped { get; set; } = new Dictionary<string, int>();
    }
}
