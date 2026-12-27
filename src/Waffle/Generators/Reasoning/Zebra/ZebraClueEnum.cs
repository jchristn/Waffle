namespace Waffle.Generators.Reasoning.Zebra
{
    /// <summary>
    /// What a clue of a house puzzle says about one or two values.
    /// </summary>
    internal enum ZebraClueEnum
    {
        /// <summary>
        /// A is in house Number.
        /// </summary>
        At,

        /// <summary>
        /// A is not in house Number.
        /// </summary>
        NotAt,

        /// <summary>
        /// A and B are in the same house.
        /// </summary>
        Same,

        /// <summary>
        /// A and B are in different houses.
        /// </summary>
        Different,

        /// <summary>
        /// A is in the house directly to the left of B.
        /// </summary>
        DirectlyLeft,

        /// <summary>
        /// A is somewhere to the left of B.
        /// </summary>
        LeftOf,

        /// <summary>
        /// A and B are in neighboring houses.
        /// </summary>
        NextTo,

        /// <summary>
        /// Exactly Number houses are between A and B.
        /// </summary>
        Between
    }
}
