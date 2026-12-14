namespace Waffle.Subjects
{
    using System.Collections.Generic;

    /// <summary>
    /// A subject built from a spec, with the secret values it holds (for redaction) and any warnings.
    /// </summary>
    public class SubjectBuildResult
    {
        /// <summary>
        /// The subject. Dispose it when done.
        /// </summary>
        public ISubject? Subject { get; set; } = null;

        /// <summary>
        /// Secret values (keys, header values) to scrub from anything written.
        /// </summary>
        public List<string> SecretValues { get; set; } = new List<string>();

        /// <summary>
        /// Warnings, for example a literal API key that may end up in shell history.
        /// </summary>
        public List<string> Warnings { get; set; } = new List<string>();
    }
}
