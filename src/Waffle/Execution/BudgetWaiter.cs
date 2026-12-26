namespace Waffle.Execution
{
    using System.Collections.Generic;
    using System.Threading.Tasks;

    /// <summary>
    /// A request that wants room in a budget.
    /// </summary>
    internal sealed class BudgetWaiter<TAsk, TRoom> where TRoom : class, IBudgetRoom
    {
        /// <summary>
        /// What is asked for.
        /// </summary>
        internal TAsk Ask { get; }

        /// <summary>
        /// Rooms that this request is part of.
        /// </summary>
        internal List<TRoom> Inside { get; }

        /// <summary>
        /// Ends with the room, or null when there is none.
        /// </summary>
        internal TaskCompletionSource<TRoom?> Answer { get; } = new TaskCompletionSource<TRoom?>(TaskCreationOptions.RunContinuationsAsynchronously);

        internal BudgetWaiter(TAsk ask, List<TRoom> inside)
        {
            Ask = ask;
            Inside = Guard.NotNull(inside, nameof(inside));
        }
    }
}
