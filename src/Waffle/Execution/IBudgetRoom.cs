namespace Waffle.Execution
{
    /// <summary>
    /// Room that a budget has set aside.
    /// </summary>
    internal interface IBudgetRoom
    {
        /// <summary>
        /// Requests that wait for room and are part of the work this room was given for. While there are any, waiting for this
        /// room to come back would be waiting for oneself. Only used with the lock of the budget held.
        /// </summary>
        int WaitingInside { get; set; }
    }
}
