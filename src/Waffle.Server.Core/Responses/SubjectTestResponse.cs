namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// Result of a connection test.
    /// </summary>
    public class SubjectTestResponse
    {
        private string _Message = "";
        private double _DurationMs = 0;
        private List<string> _Warnings = new List<string>();

        /// <summary>
        /// Whether the subject answered.
        /// </summary>
        public bool Succeeded { get; set; } = false;

        /// <summary>
        /// What happened.
        /// </summary>
        public string Message
        {
            get { return _Message; }
            set { _Message = value ?? ""; }
        }

        /// <summary>
        /// Stable code when it failed: <c>endpointBlocked</c>, <c>endpointUnreachable</c>, <c>endpointRejected</c>, <c>subjectInvalid</c>, <c>runnerRequired</c>, <c>emptyReply</c>, or a code of the runner protocol when a runner tested it.
        /// </summary>
        public string? ErrorCode { get; set; }

        /// <summary>
        /// Model that answered.
        /// </summary>
        public string? ServedModel { get; set; }

        /// <summary>
        /// First 200 characters of the reply.
        /// </summary>
        public string? Reply { get; set; }

        /// <summary>
        /// Duration.
        /// </summary>
        public double DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Warnings, such as an address that points to the server itself.
        /// </summary>
        public List<string> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = Require.NoNulls(value); }
        }
    }
}
