namespace Waffle.Cases
{
    using System;
    using Waffle.Suites;

    /// <summary>
    /// A selected template and the suite it came from.
    /// </summary>
    public class TemplateRef
    {
        private OwnCases? _Own = null;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="suite">Suite. Not null.</param>
        /// <param name="template">Template. Not null.</param>
        public TemplateRef(LoadedSuite suite, CaseTemplate template)
        {
            Suite = suite ?? throw new ArgumentNullException(nameof(suite));
            Template = template ?? throw new ArgumentNullException(nameof(template));
        }

        /// <summary>
        /// Suite.
        /// </summary>
        public LoadedSuite Suite { get; }

        /// <summary>
        /// Template.
        /// </summary>
        public CaseTemplate Template { get; }

        // Own cases of the template, and which generated ones they replace.
        internal OwnCases Own
        {
            get { return _Own ??= new OwnCases(Suite, Template); }
        }
    }
}
