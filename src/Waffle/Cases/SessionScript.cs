namespace Waffle.Cases
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One independent conversation within a case. Most cases have one session; consistency cases compare several.
    /// </summary>
    public class SessionScript
    {
        private List<TurnScript> _Turns = new List<TurnScript>();
        private List<string>? _CarriedFiles = null;

        /// <summary>
        /// System prompt, or null.
        /// </summary>
        public string? System { get; set; }

        /// <summary>
        /// User turns in order. At least one.
        /// </summary>
        public List<TurnScript> Turns
        {
            get { return _Turns; }
            set { _Turns = value ?? new List<TurnScript>(); }
        }

        /// <summary>
        /// Tools and files for an agent session, or null for a text session.
        /// </summary>
        public ToolEnvironment? Tools { get; set; }

        /// <summary>
        /// Paths of files that this session takes over from the session before it, as they stood at its end. They join the files of Tools
        /// and replace one with the same path. A file that does not exist then is left out. Nothing else of the earlier session is visible here.
        /// Null (default) takes over nothing.
        /// </summary>
        /// <exception cref="ArgumentException">A path is null.</exception>
        public List<string>? CarriedFiles
        {
            get { return _CarriedFiles; }
            set { _CarriedFiles = value == null ? null : Guard.NoNulls(value); }
        }
    }
}
