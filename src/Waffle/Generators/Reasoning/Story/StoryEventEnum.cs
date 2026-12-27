namespace Waffle.Generators.Reasoning.Story
{
    /// <summary>
    /// What happens in a shop.
    /// </summary>
    internal enum StoryEventEnum
    {
        /// <summary>
        /// Count boxes of Size things arrive, each paid with Money.
        /// </summary>
        Delivery,

        /// <summary>
        /// Count things are sold at the price of the day.
        /// </summary>
        Sale,

        /// <summary>
        /// Count things are sold for Money less than the price of the day.
        /// </summary>
        Reduced,

        /// <summary>
        /// One in Size of the things on the shelf is sold.
        /// </summary>
        Part,

        /// <summary>
        /// The price is Money from this day on.
        /// </summary>
        Price,

        /// <summary>
        /// Count things sold on the day Size come back for what was paid.
        /// </summary>
        Return,

        /// <summary>
        /// Count things break.
        /// </summary>
        Broken,

        /// <summary>
        /// Money is paid from the till.
        /// </summary>
        Bill
    }
}
