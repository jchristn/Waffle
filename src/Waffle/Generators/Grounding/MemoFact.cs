namespace Waffle.Generators.Grounding
{
    using System.Collections.Generic;

    /// <summary>
    /// One fact a project memo may state.
    /// </summary>
    public class MemoFact
    {
        /// <summary>
        /// Attribute key, for example owner.
        /// </summary>
        public string Key { get; set; } = "";

        /// <summary>
        /// The question that asks for the fact.
        /// </summary>
        public string Question { get; set; } = "";

        /// <summary>
        /// What the question asks about, as a clause ("who leads the project").
        /// </summary>
        public string Topic { get; set; } = "";

        /// <summary>
        /// The value.
        /// </summary>
        public string Value { get; set; } = "";

        /// <summary>
        /// A different, plausible value a hallucinating model would state.
        /// </summary>
        public string Invented { get; set; } = "";

        /// <summary>
        /// The memo sentence stating the value.
        /// </summary>
        public string Sentence { get; set; } = "";

        /// <summary>
        /// The sentence a hallucinating model writes for the invented value.
        /// </summary>
        public string InventedSentence { get; set; } = "";

        /// <summary>
        /// Accepted answers.
        /// </summary>
        public List<string> Expected { get; set; } = new List<string>();
    }
}
