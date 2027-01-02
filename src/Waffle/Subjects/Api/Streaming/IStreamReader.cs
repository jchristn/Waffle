namespace Waffle.Subjects.Api.Streaming
{
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Reads the events of a streamed response. One instance reads one stream.
    /// </summary>
    internal interface IStreamReader
    {
        /// <summary>
        /// Read the data of the next event.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Data, or null at the end of the stream.</returns>
        Task<string?> ReadAsync(CancellationToken token);
    }
}
