namespace Waffle.Generators.Grounding
{
    using System.Collections.Generic;

    /// <summary>
    /// One fact a project memo may state.
    /// </summary>
    public class MemoFact
    {
        private string _Key = "";
        private string _Question = "";
        private string _Topic = "";
        private string _Value = "";
        private string _Invented = "";
        private string _Sentence = "";
        private string _InventedSentence = "";
        private List<string> _Expected = new List<string>();

        /// <summary>
        /// Attribute key, for example owner.
        /// </summary>
        public string Key
        {
            get { return _Key; }
            set { _Key = value ?? ""; }
        }

        /// <summary>
        /// The question that asks for the fact.
        /// </summary>
        public string Question
        {
            get { return _Question; }
            set { _Question = value ?? ""; }
        }

        /// <summary>
        /// What the question asks about, as a clause ("who leads the project").
        /// </summary>
        public string Topic
        {
            get { return _Topic; }
            set { _Topic = value ?? ""; }
        }

        /// <summary>
        /// The value.
        /// </summary>
        public string Value
        {
            get { return _Value; }
            set { _Value = value ?? ""; }
        }

        /// <summary>
        /// A different, plausible value a hallucinating model would state.
        /// </summary>
        public string Invented
        {
            get { return _Invented; }
            set { _Invented = value ?? ""; }
        }

        /// <summary>
        /// The memo sentence stating the value.
        /// </summary>
        public string Sentence
        {
            get { return _Sentence; }
            set { _Sentence = value ?? ""; }
        }

        /// <summary>
        /// The sentence a hallucinating model writes for the invented value.
        /// </summary>
        public string InventedSentence
        {
            get { return _InventedSentence; }
            set { _InventedSentence = value ?? ""; }
        }

        /// <summary>
        /// Accepted answers.
        /// </summary>
        public List<string> Expected
        {
            get { return _Expected; }
            set { _Expected = value ?? new List<string>(); }
        }
    }
}
