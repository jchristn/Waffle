namespace Waffle.Subjects
{
    using System.Collections.Generic;

    /// <summary>
    /// A subject built from a spec, with the secret values it holds (for redaction) and any warnings.
    /// </summary>
    public class SubjectBuildResult
    {
        private List<string> _SecretValues = new List<string>();
        private List<string> _Warnings = new List<string>();

        /// <summary>
        /// The subject. Dispose it when done.
        /// </summary>
        public ISubject? Subject { get; set; } = null;

        /// <summary>
        /// Secret values (keys, header values) to scrub from anything written.
        /// </summary>
        public List<string> SecretValues
        {
            get { return _SecretValues; }
            set { _SecretValues = value ?? new List<string>(); }
        }

        /// <summary>
        /// Warnings, for example a literal API key that may end up in shell history.
        /// </summary>
        public List<string> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = value ?? new List<string>(); }
        }
    }
}
