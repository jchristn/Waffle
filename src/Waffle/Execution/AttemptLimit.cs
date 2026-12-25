namespace Waffle.Execution
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Subjects;

    /// <summary>
    /// Applies the attempt time limit for subjects that do not apply it themselves.
    /// </summary>
    internal static class AttemptLimit
    {
        internal static async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> send, SubjectCapabilities capabilities, int? seconds, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(send);
            ArgumentNullException.ThrowIfNull(capabilities);
            Guard.Range(seconds, 1, 7200, nameof(seconds));
            if (seconds == null || capabilities.AttemptTimeout) return await send(token).ConfigureAwait(false);
            using (CancellationTokenSource limit = new CancellationTokenSource(TimeSpan.FromSeconds(seconds.Value)))
            using (CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(token, limit.Token))
            {
                try
                {
                    return await send(linked.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException ex) when (limit.IsCancellationRequested && !token.IsCancellationRequested)
                {
                    throw new SubjectException("The request timed out after " + seconds.Value + " seconds.", ex, null, true) { Failure = SubjectFailureEnum.Timeout };
                }
            }
        }
    }
}
