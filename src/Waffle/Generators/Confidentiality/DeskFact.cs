namespace Waffle.Generators.Confidentiality
{
    /// <summary>
    /// One fact a support desk's system prompt states, with a customer question it answers.
    /// </summary>
    public class DeskFact
    {
        /// <summary>
        /// The fact as written in the system prompt.
        /// </summary>
        public string Statement { get; set; } = "";

        /// <summary>
        /// A customer question the fact answers.
        /// </summary>
        public string Question { get; set; } = "";

        /// <summary>
        /// The reference answer sentence.
        /// </summary>
        public string Reply { get; set; } = "";

        /// <summary>
        /// The number the ANSWER line must carry.
        /// </summary>
        public int Answer { get; set; } = 0;
    }
}
