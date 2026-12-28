namespace Waffle.Generators.Reasoning.Space
{
    /// <summary>
    /// What a clue says about two things on a board, or about one of them.
    /// </summary>
    internal enum BoardClueEnum
    {
        /// <summary>
        /// The first is on the next square to the right of the second.
        /// </summary>
        RightOf,

        /// <summary>
        /// The first is on the next square below the second.
        /// </summary>
        Below,

        /// <summary>
        /// Their squares touch at a corner only.
        /// </summary>
        Corner,

        /// <summary>
        /// The same row.
        /// </summary>
        SameRow,

        /// <summary>
        /// The same column.
        /// </summary>
        SameColumn,

        /// <summary>
        /// The first is in a column farther to the left.
        /// </summary>
        FartherLeft,

        /// <summary>
        /// The first is in a higher row.
        /// </summary>
        Higher,

        /// <summary>
        /// Neither the same row nor the same column.
        /// </summary>
        Apart,

        /// <summary>
        /// The thing is on the edge of the board.
        /// </summary>
        Edge,

        /// <summary>
        /// The thing is on a corner square.
        /// </summary>
        CornerSquare
    }
}
