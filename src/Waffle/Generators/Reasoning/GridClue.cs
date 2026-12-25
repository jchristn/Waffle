namespace Waffle.Generators.Reasoning
{
    /// <summary>
    /// One clue of a logic grid: kind 0 person-pet, 1 person-color, 2 color-pet; positive or negative.
    /// </summary>
    public class GridClue
    {
        private int _Kind = 0;
        private int _A = 0;
        private int _B = 0;

        /// <summary>
        /// Clue kind: 0 person owns pet, 1 person lives in color, 2 color house owns pet.
        /// </summary>
        public int Kind
        {
            get { return _Kind; }
            set { _Kind = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// First index (person, or color for kind 2).
        /// </summary>
        public int A
        {
            get { return _A; }
            set { _A = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Second index (pet or color).
        /// </summary>
        public int B
        {
            get { return _B; }
            set { _B = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// True for "does", false for "does not".
        /// </summary>
        public bool Positive { get; set; } = true;
    }
}
