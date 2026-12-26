namespace Waffle.Hosting
{
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A token or cost budget shared by several evaluators. Waffle asks it before every request to a subject, with the most
    /// the request is expected to use, and tells it afterwards what the request really used. Judge requests are not
    /// included. Implementations must be thread safe. SharedTokenBudget is one that lives in memory.
    /// </summary>
    public interface ITokenBudget
    {
        /// <summary>
        /// Set tokens aside for a request that is about to be sent. An implementation may wait for requests in flight to give
        /// tokens back before it answers. Waffle does not count that time as time of the subject.
        /// </summary>
        /// <param name="request">What the request may use at most. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The reservation, or null when the budget has no room. The run then sends nothing more, lets requests in
        /// flight finish and is marked incomplete.</returns>
        Task<ITokenReservation?> ReserveAsync(TokenBudgetRequest request, CancellationToken token);
    }
}
