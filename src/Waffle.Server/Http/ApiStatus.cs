namespace Waffle.Server.Http
{
    using Waffle.Server.Core;

    /// <summary>
    /// A JSON response with another status than the route describes.
    /// </summary>
    public sealed class ApiStatus
    {
        /// <summary>
        /// HTTP status.
        /// </summary>
        public int Status { get; }

        /// <summary>
        /// Response body.
        /// </summary>
        public object Body { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="status">HTTP status, 200 to 599.</param>
        /// <param name="body">Response body.</param>
        public ApiStatus(int status, object body)
        {
            Status = Require.Range(status, 200, 599, nameof(status));
            Body = Require.NotNull(body, nameof(body));
        }
    }
}
