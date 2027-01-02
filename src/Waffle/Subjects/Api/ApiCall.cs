namespace Waffle.Subjects.Api
{
    using System;
    using System.Collections.Generic;
    using System.Net.Http;
    using Waffle.Subjects.Api.Streaming;

    /// <summary>
    /// One HTTP call to a provider.
        /// Minimum 1, maximum 7200.
        /// Minimum 1, maximum 7200.
        /// Minimum 1, maximum 7200.
    /// </summary>
    internal sealed class ApiCall
    {
        private HttpMethod _Method = HttpMethod.Post;
        private string _Url = "";
        private int? _AttemptTimeoutSeconds = null;
        private int? _FirstOutputTimeoutSeconds = null;
        private int? _IdleTimeoutSeconds = null;

        internal HttpMethod Method
        {
            get { return _Method; }
            set { _Method = Guard.NotNull(value); }
        }

        internal string Url
        {
            get { return _Url; }
            set { _Url = Guard.NotNull(value); }
        }

        internal string? Body { get; set; }

        internal Dictionary<string, string>? Headers { get; set; }

        internal Func<IStreamAssembler>? Assembler { get; set; }

        // Whether a streamed response has one JSON document on each line. Otherwise it has server-sent events.
        internal bool Lines { get; set; } = false;

        internal int? AttemptTimeoutSeconds
        {
            get { return _AttemptTimeoutSeconds; }
            set { _AttemptTimeoutSeconds = Guard.Range(value, 1, 7200); }
        }

        internal int? FirstOutputTimeoutSeconds
        {
            get { return _FirstOutputTimeoutSeconds; }
            set { _FirstOutputTimeoutSeconds = Guard.Range(value, 1, 7200); }
        }

        internal int? IdleTimeoutSeconds
        {
            get { return _IdleTimeoutSeconds; }
            set { _IdleTimeoutSeconds = Guard.Range(value, 1, 7200); }
        }

        internal bool Capture { get; set; } = false;
    }
}
