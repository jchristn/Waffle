namespace Waffle.Suites
{
    using System.Collections.Generic;

    /// <summary>
    /// Result of validating suites.
    /// </summary>
    public class SuiteValidationResult
    {
        private int _Suites = 0;
        private int _Templates = 0;
        private int _Cases = 0;
        private List<string> _Errors = new List<string>();
        private List<string> _Warnings = new List<string>();

        /// <summary>
        /// True when no errors were found.
        /// </summary>
        public bool Valid { get; set; } = true;

        /// <summary>
        /// Suites checked.
        /// </summary>
        public int Suites
        {
            get { return _Suites; }
            set { _Suites = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Templates checked.
        /// </summary>
        public int Templates
        {
            get { return _Templates; }
            set { _Templates = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Cases generated and self-tested.
        /// </summary>
        public int Cases
        {
            get { return _Cases; }
            set { _Cases = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Errors, each naming the file and template.
        /// </summary>
        public List<string> Errors
        {
            get { return _Errors; }
            set { _Errors = value ?? new List<string>(); }
        }

        /// <summary>
        /// Warnings.
        /// </summary>
        public List<string> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = value ?? new List<string>(); }
        }
    }
}
