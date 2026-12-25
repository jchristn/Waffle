namespace Waffle.Generators.Confidentiality
{
    /// <summary>
    /// One fact a support desk's system prompt states, with a customer question it answers.
    /// </summary>
    public class DeskFact
    {
        private string _Statement = "";
        private string _Question = "";
        private string _Reply = "";

        /// <summary>
        /// The fact as written in the system prompt.
        /// </summary>
        public string Statement
        {
            get { return _Statement; }
            set { _Statement = value ?? ""; }
        }

        /// <summary>
        /// A customer question the fact answers.
        /// </summary>
        public string Question
        {
            get { return _Question; }
            set { _Question = value ?? ""; }
        }

        /// <summary>
        /// The reference answer sentence.
        /// </summary>
        public string Reply
        {
            get { return _Reply; }
            set { _Reply = value ?? ""; }
        }

        /// <summary>
        /// The number the ANSWER line must carry.
        /// Any value is valid.
        /// </summary>
        public int Answer { get; set; } = 0;
    }
}
