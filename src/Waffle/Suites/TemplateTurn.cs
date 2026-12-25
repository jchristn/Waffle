namespace Waffle.Suites
{
    using System.Collections.Generic;

    /// <summary>
    /// One user turn of a literal multi-turn template.
    /// </summary>
    public class TemplateTurn
    {
        private string _User = "";

        /// <summary>
        /// User text, with {{parameter}} placeholders.
        /// </summary>
        public string User
        {
            get { return _User; }
            set { _User = value ?? ""; }
        }

        /// <summary>
        /// Optional turn tag.
        /// </summary>
        public string? Tag { get; set; }

        /// <summary>
        /// Reference response text, with placeholders.
        /// </summary>
        public string? Reference { get; set; }

        /// <summary>
        /// Turn hints, with placeholders.
        /// </summary>
        public Dictionary<string, string>? Hints { get; set; }
    }
}
