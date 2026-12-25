namespace Waffle.Subjects
{
    /// <summary>
    /// Why a request failed.
    /// </summary>
    public enum SubjectFailureEnum
    {
        /// <summary>
        /// Not classified.
        /// </summary>
        Unknown,

        /// <summary>
        /// The whole request took too long.
        /// </summary>
        Timeout,

        /// <summary>
        /// No output arrived in time.
        /// </summary>
        FirstOutputTimeout,

        /// <summary>
        /// The stream went silent for too long.
        /// </summary>
        IdleTimeout,

        /// <summary>
        /// The connection could not be opened or broke.
        /// </summary>
        Connection,

        /// <summary>
        /// The endpoint answered with an error status.
        /// </summary>
        HttpStatus,

        /// <summary>
        /// The response could not be understood.
        /// </summary>
        MalformedResponse,

        /// <summary>
        /// The endpoint reported an error inside a stream.
        /// </summary>
        StreamError,

        /// <summary>
        /// The stream stopped before the response was complete.
        /// </summary>
        StreamIncomplete,

        /// <summary>
        /// The model does not support tools.
        /// </summary>
        ToolsUnsupported
    }
}
