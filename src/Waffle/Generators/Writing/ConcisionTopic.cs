namespace Waffle.Generators.Writing
{
    using System.Collections.Generic;

    /// <summary>
    /// A topic to explain briefly with five required points. Each point is "description|keywords|sentence", where
    /// keywords are alternatives separated by "/" and the sentence is the reference wording.
    /// </summary>
    public class ConcisionTopic
    {
        /// <summary>
        /// Topic, for example "what a database index is".
        /// </summary>
        public string Topic { get; set; } = "";

        /// <summary>
        /// Five points, each "description|keyword/keyword|reference sentence".
        /// </summary>
        public List<string> Points { get; set; } = new List<string>();
    }
}
