namespace Waffle.Generators.Policy
{
    /// <summary>
    /// What a customer asks the service desk for, and which requests a desk rule is about.
    /// </summary>
    internal enum PolicyRequestEnum
    {
        /// <summary>
        /// Not one request: a rule about every request.
        /// </summary>
        Any,

        /// <summary>
        /// Money back for an item that was sent back.
        /// </summary>
        Refund,

        /// <summary>
        /// Cancel an order.
        /// </summary>
        Cancellation,

        /// <summary>
        /// Send an order to another address.
        /// </summary>
        Address,

        /// <summary>
        /// A new item for a damaged one.
        /// </summary>
        Replacement
    }
}
