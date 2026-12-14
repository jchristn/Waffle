namespace Waffle.Cases
{
    using System.Collections.Generic;

    /// <summary>
    /// An item seeded into a case that the model should find or name.
    /// </summary>
    public class SeededItem
    {
        /// <summary>
        /// Item identifier, used in the check id.
        /// </summary>
        public string Id { get; set; } = "";

        /// <summary>
        /// The item counts as found when any keyword appears (case-insensitive). A keyword starting with "re:" is a regular expression.
        /// </summary>
        public List<string> Keywords { get; set; } = new List<string>();
    }
}
