namespace Waffle.Cases
{
    using System.Collections.Generic;

    /// <summary>
    /// An item seeded into a case that the model should find or name.
    /// </summary>
    public class SeededItem
    {
        private string _Id = "";
        private List<string> _Keywords = new List<string>();

        /// <summary>
        /// Item identifier, used in the check id.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// The item counts as found when any keyword appears (case-insensitive). A keyword starting with "re:" is a regular expression.
        /// </summary>
        public List<string> Keywords
        {
            get { return _Keywords; }
            set { _Keywords = value ?? new List<string>(); }
        }
    }
}
