namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One of several separate conversations of a literal template or an own case.
    /// </summary>
    public class TemplateSession
    {
        private List<TemplateTurn> _Turns = new List<TemplateTurn>();

        /// <summary>
        /// System prompt, or null (default).
        /// </summary>
        public string? System { get; set; }

        /// <summary>
        /// User turns in order. At least one. Null becomes empty; an entry must not be null.
        /// </summary>
        /// <exception cref="ArgumentException">An entry is null.</exception>
        public List<TemplateTurn> Turns
        {
            get { return _Turns; }
            set { _Turns = value == null ? new List<TemplateTurn>() : Guard.NoNulls(value); }
        }

        /// <summary>
        /// Tool environment of this conversation, or null (default).
        /// </summary>
        public TemplateTools? Tools { get; set; }
    }
}
