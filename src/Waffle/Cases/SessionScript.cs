namespace Waffle.Cases
{
    using System.Collections.Generic;

    /// <summary>
    /// One independent conversation within a case. Most cases have one session; consistency cases compare several.
    /// </summary>
    public class SessionScript
    {
        private List<TurnScript> _Turns = new List<TurnScript>();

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
    }
}
