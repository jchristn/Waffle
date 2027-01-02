namespace Waffle.Generators.Grounding.Memo
{
    /// <summary>
    /// What a statement of a memo says about a fact.
    /// </summary>
    internal enum MemoStatementEnum
    {
        /// <summary>
        /// The fact of one entry.
        /// </summary>
        Direct,

        /// <summary>
        /// Two entries have the same fact.
        /// </summary>
        Same,

        /// <summary>
        /// Every entry of a group has the fact, with at most one exception.
        /// </summary>
        Rule,

        /// <summary>
        /// The fact of one entry in the past. It says nothing about the present.
        /// </summary>
        Past,

        /// <summary>
        /// Two entries had the same fact in the past.
        /// </summary>
        PastSame,

        /// <summary>
        /// Most entries of a group have the fact. It says nothing about one of them.
        /// </summary>
        Most
    }
}
