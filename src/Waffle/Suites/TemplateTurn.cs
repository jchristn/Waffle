namespace Waffle.Suites
{
    using System.Collections.Generic;

    /// <summary>
    /// One user turn of a literal multi-turn template.
    /// </summary>
    public class TemplateTurn
    {
        /// <summary>
        /// User text, with {{parameter}} placeholders.
        /// </summary>
        public string User { get; set; } = "";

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
