namespace Waffle.Generators.Writing
{
    using System.Collections.Generic;

    /// <summary>
    /// A topic to explain briefly with five required points. Each point is "description|keywords|sentence", where
    /// keywords are alternatives separated by "/" and the sentence is the reference wording.
    /// </summary>
    public class ConcisionTopic
    {
        private string _Topic = "";
        private List<string> _Points = new List<string>();

        /// <summary>
        /// Topic, for example "what a database index is".
        /// </summary>
        public string Topic
        {
            get { return _Topic; }
            set { _Topic = value ?? ""; }
        }

        /// <summary>
        /// Five points, each "description|keyword/keyword|reference sentence".
        /// </summary>
        public List<string> Points
        {
            get { return _Points; }
            set { _Points = value ?? new List<string>(); }
        }
    }
}
