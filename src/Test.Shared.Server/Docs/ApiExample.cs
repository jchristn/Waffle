namespace Test.Shared.Server.Docs
{
    using System;

    /// <summary>
    /// A request and the response a server gave to it, shortened for a document.
    /// </summary>
    internal sealed class ApiExample
    {
        /// <summary>Method, path and query, then the body after an empty line.</summary>
        public string Request { get; }

        /// <summary>Status.</summary>
        public int Status { get; }

        /// <summary>Body of the response. Empty for none.</summary>
        public string Response { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="request">Request.</param>
        /// <param name="status">Status, 100 to 599.</param>
        /// <param name="response">Response.</param>
        public ApiExample(string request, int status, string response)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(request);
            ArgumentNullException.ThrowIfNull(response);
            if (status < 100 || status > 599) throw new ArgumentOutOfRangeException(nameof(status));
            Request = request;
            Status = status;
            Response = response;
        }
    }
}
