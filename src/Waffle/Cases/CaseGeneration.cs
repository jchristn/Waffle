namespace Waffle.Cases
{
    using System;
    using System.Collections.Generic;
    using Waffle.Reporting;

    /// <summary>
    /// Cases generated for a run, with notes about dimensions that could not reach their case targets.
    /// </summary>
    public class CaseGeneration
    {
        private List<CaseInstance> _Cases = new List<CaseInstance>();
        private List<string> _Warnings = new MessageLog();
        private Dictionary<string, int> _VariantsPerTemplate = new Dictionary<string, int>();
        private Dictionary<string, int> _RepeatsSkipped = new Dictionary<string, int>();

        /// <summary>
        /// Cases in suite and template order, variants ascending.
        /// </summary>
        public List<CaseInstance> Cases
        {
            get { return _Cases; }
            set { _Cases = value ?? new List<CaseInstance>(); }
        }

        /// <summary>
        /// One line per dimension or sub-dimension below its target.
        /// </summary>
        public List<string> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = value ?? new List<string>(); }
        }

        /// <summary>
        /// Variants generated per template id.
        /// </summary>
        public Dictionary<string, int> VariantsPerTemplate
        {
            get { return _VariantsPerTemplate; }
            set { _VariantsPerTemplate = value ?? new Dictionary<string, int>(); }
        }

        /// <summary>
        /// Repeated cases skipped per template id.
        /// </summary>
        public Dictionary<string, int> RepeatsSkipped
        {
            get { return _RepeatsSkipped; }
            set { _RepeatsSkipped = value ?? new Dictionary<string, int>(); }
        }

        internal Dictionary<string, double> GeneratorMs { get; } = new Dictionary<string, double>(StringComparer.Ordinal);
    }
}
