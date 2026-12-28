namespace Waffle.Generators.Reasoning.Space
{
    /// <summary>
    /// A clue about the places of one or two things.
    /// </summary>
    internal sealed class BoardClue
    {
        internal BoardClueEnum Kind { get; }

        internal int First { get; }

        /// <summary>
        /// The other thing. The same as the first in a clue about one thing.
        /// </summary>
        internal int Second { get; }

        internal bool Single
        {
            get { return Kind == BoardClueEnum.Edge || Kind == BoardClueEnum.CornerSquare; }
        }

        internal BoardClue(BoardClueEnum kind, int first, int second)
        {
            Kind = Guard.Defined(kind);
            First = Guard.AtLeastZero(first);
            Second = Guard.AtLeastZero(second);
        }

        // Whether the clue holds with the two things on these squares.
        internal bool Holds(int a, int b, int columns, int rows)
        {
            int ac = a % columns;
            int ar = a / columns;
            int bc = b % columns;
            int br = b / columns;
            switch (Kind)
            {
                case BoardClueEnum.RightOf: return ar == br && ac == bc + 1;
                case BoardClueEnum.Below: return ac == bc && ar == br + 1;
                case BoardClueEnum.Corner: return System.Math.Abs(ac - bc) == 1 && System.Math.Abs(ar - br) == 1;
                case BoardClueEnum.SameRow: return ar == br;
                case BoardClueEnum.SameColumn: return ac == bc;
                case BoardClueEnum.FartherLeft: return ac < bc;
                case BoardClueEnum.Higher: return ar < br;
                case BoardClueEnum.Apart: return ac != bc && ar != br;
                case BoardClueEnum.Edge: return ac == 0 || ar == 0 || ac == columns - 1 || ar == rows - 1;
                default: return (ac == 0 || ac == columns - 1) && (ar == 0 || ar == rows - 1);
            }
        }

        internal string Say(string first, string second)
        {
            switch (Kind)
            {
                case BoardClueEnum.RightOf: return "The " + first + " is on the next square to the right of the " + second + ".";
                case BoardClueEnum.Below: return "The " + first + " is on the next square below the " + second + ".";
                case BoardClueEnum.Corner: return "The squares of the " + first + " and the " + second + " touch only at a corner.";
                case BoardClueEnum.SameRow: return "The " + first + " is in the same row as the " + second + ".";
                case BoardClueEnum.SameColumn: return "The " + first + " is in the same column as the " + second + ".";
                case BoardClueEnum.FartherLeft: return "The column of the " + first + " is farther to the left than the column of the " + second + ".";
                case BoardClueEnum.Higher: return "The row of the " + first + " is higher up than the row of the " + second + ".";
                case BoardClueEnum.Apart: return "The " + first + " and the " + second + " are neither in the same row nor in the same column.";
                case BoardClueEnum.Edge: return "The " + first + " is on a square at the edge of the board.";
                default: return "The " + first + " is on one of the four corner squares of the board.";
            }
        }
    }
}
