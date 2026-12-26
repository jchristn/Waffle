namespace Waffle.Server.Core.Services
{
    using System.Collections.Generic;
    using Waffle.Exceptions;
    using Waffle.Subjects;

    /// <summary>
    /// Why an endpoint gave no list of models: the <c>reason</c> of the error <c>endpointFailed</c>.
    /// </summary>
    public static class ModelListProblems
    {
        /// <summary>
        /// Nothing accepts connections at the address.
        /// </summary>
        public const string Unreachable = "unreachable";

        /// <summary>
        /// The endpoint did not answer in time.
        /// </summary>
        public const string TimedOut = "timedOut";

        /// <summary>
        /// The endpoint refused the key, or asks for one.
        /// </summary>
        public const string Unauthorized = "unauthorized";

        /// <summary>
        /// The endpoint answers, but not with a list of models.
        /// </summary>
        public const string NotOffered = "notOffered";

        /// <summary>
        /// The endpoint answered with another error.
        /// </summary>
        public const string Refused = "refused";

        /// <summary>
        /// The runner that asked the endpoint reported a failure.
        /// </summary>
        public const string RunnerFailed = "runnerFailed";

        /// <summary>
        /// Every reason.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string> { Unreachable, TimedOut, Unauthorized, NotOffered, Refused, RunnerFailed }.AsReadOnly();

        /// <summary>
        /// The reason of a failure.
        /// </summary>
        /// <param name="exception">Failure of the endpoint.</param>
        /// <returns>One of <see cref="All"/>.</returns>
        public static string Of(WaffleException exception)
        {
            Require.NotNull(exception, nameof(exception));
            if (exception is not SubjectException failure) return Refused;
            if (failure.StatusCode is 401 or 403) return Unauthorized;
            if (failure.StatusCode is 404 or 405 or 501 || failure.Failure == SubjectFailureEnum.MalformedResponse) return NotOffered;
            if (failure.StatusCode != null) return Refused;
            return failure.Failure is SubjectFailureEnum.Timeout or SubjectFailureEnum.FirstOutputTimeout or SubjectFailureEnum.IdleTimeout ? TimedOut : failure.Failure == SubjectFailureEnum.Connection ? Unreachable : Refused;
        }
    }
}
