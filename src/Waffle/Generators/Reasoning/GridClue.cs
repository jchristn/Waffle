namespace Waffle.Generators.Reasoning
{
    /// <summary>
    /// One clue of a logic grid: kind 0 person-pet, 1 person-color, 2 color-pet; positive or negative.
    /// </summary>
    public class GridClue
    {
        /// <summary>
        /// Clue kind: 0 person owns pet, 1 person lives in color, 2 color house owns pet.
        /// </summary>
        public int Kind { get; set; } = 0;

        /// <summary>
        /// First index (person, or color for kind 2).
        /// </summary>
        public int A { get; set; } = 0;

        /// <summary>
        /// Second index (pet or color).
        /// </summary>
        public int B { get; set; } = 0;

        /// <summary>
        /// True for "does", false for "does not".
        /// </summary>
        public bool Positive { get; set; } = true;
    }
}
