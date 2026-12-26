namespace Waffle.Exceptions
{
    using System;
    using Waffle.Subjects;

    /// <summary>
    /// Thrown when a subject (or judge) request fails. Transient failures are retried by the scheduler.
    /// </summary>
    public class SubjectException : WaffleException
    {
        private SubjectFailureEnum _Failure = SubjectFailureEnum.Unknown;

        /// <summary>
        /// HTTP status code or process exit code, when there is one. Null otherwise.
        /// </summary>
        public int? StatusCode { get; }

        /// <summary>
        /// True when retrying may succeed (429, 502, 503, 504, connection reset, timeout).
        /// </summary>
        public bool IsTransient { get; }

        /// <summary>
        /// Delay the server asked for before retrying (Retry-After), or null. A negative delay becomes zero.
        /// </summary>
        public TimeSpan? RetryAfter { get; }

        /// <summary>
        /// Why the request failed. Default Unknown.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public SubjectFailureEnum Failure
        {
            get { return _Failure; }
            set { _Failure = Guard.Defined(value); }
        }

        /// <summary>
        /// Whether no connection could be opened at all: the connection was refused, or the host or network is not known or not
        /// reachable. A connection that broke, a slow endpoint and an error answer are something else. Default false.
        /// </summary>
        public bool Unreachable { get; set; } = false;

        /// <summary>
        /// Measurements of the failed attempt, or null when the subject does not measure.
        /// </summary>
        public SubjectExchange? Exchange { get; set; }

        /// <summary>
        /// Instantiate the exception.
        /// </summary>
        /// <param name="message">Message with context. Must not contain secrets.</param>
        /// <param name="statusCode">HTTP status or exit code, or null. Any value is valid.</param>
        /// <param name="isTransient">True when a retry may succeed.</param>
        /// <param name="retryAfter">Requested retry delay, or null. A negative delay becomes zero.</param>
        public SubjectException(string message, int? statusCode = null, bool isTransient = false, TimeSpan? retryAfter = null) : base(message)
        {
            StatusCode = statusCode;
            IsTransient = isTransient;
            RetryAfter = retryAfter == null ? null : Guard.AtLeastZero(retryAfter.Value);
        }

        /// <summary>
        /// Instantiate the exception with an inner exception.
        /// </summary>
        /// <param name="message">Message with context. Must not contain secrets.</param>
        /// <param name="inner">Inner exception.</param>
        /// <param name="statusCode">HTTP status or exit code, or null. Any value is valid.</param>
        /// <param name="isTransient">True when a retry may succeed.</param>
        public SubjectException(string message, Exception inner, int? statusCode = null, bool isTransient = false) : base(message, inner)
        {
            StatusCode = statusCode;
            IsTransient = isTransient;
        }

        /// <summary>
        /// Instantiate the exception with an inner exception and the delay the server asked for.
        /// </summary>
        /// <param name="message">Message with context. Must not contain secrets.</param>
        /// <param name="inner">Inner exception.</param>
        /// <param name="statusCode">HTTP status or exit code, or null. Any value is valid.</param>
        /// <param name="isTransient">True when a retry may succeed.</param>
        /// <param name="retryAfter">Requested retry delay, or null. A negative delay becomes zero.</param>
        public SubjectException(string message, Exception inner, int? statusCode, bool isTransient, TimeSpan? retryAfter) : base(message, inner)
        {
            StatusCode = statusCode;
            IsTransient = isTransient;
            RetryAfter = retryAfter == null ? null : Guard.AtLeastZero(retryAfter.Value);
        }
    }
}
