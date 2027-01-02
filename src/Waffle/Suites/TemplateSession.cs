namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One of several separate conversations of a literal template or an own case.
    /// </summary>
    public class TemplateSession
    {
        /// <summary>
        /// Most files that a conversation can take over.
        /// </summary>
        public const int MaxCarriedFiles = 1000;

        private List<TemplateTurn> _Turns = new List<TemplateTurn>();
        private List<string>? _CarriedFiles = null;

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

        /// <summary>
        /// Paths of files that this conversation takes over from the one before it, as they stood at its end, or null (default). Both need
        /// tools. At most <see cref="MaxCarriedFiles"/>, without null.
        /// </summary>
        /// <exception cref="ArgumentException">There are too many, or one is null.</exception>
        public List<string>? CarriedFiles
        {
            get { return _CarriedFiles; }
            set { _CarriedFiles = Guard.Items(value, MaxCarriedFiles); }
        }
    }
}
