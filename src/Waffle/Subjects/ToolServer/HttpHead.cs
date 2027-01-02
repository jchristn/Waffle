namespace Waffle.Subjects.ToolServer
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// The request line and the headers of a request.
    /// </summary>
    internal sealed class HttpHead
    {
        internal string Method { get; }

        internal string Path { get; }

        internal bool KeepAlive { get; }

        /// <summary>
        /// Headers by name, without regard to case. A header that came twice has both values, separated by a comma.
        /// </summary>
        internal Dictionary<string, string> Headers { get; }

        internal HttpHead(string method, string path, bool keepAlive, Dictionary<string, string> headers)
        {
            Method = Guard.NotNull(method);
            Path = Guard.NotNull(path);
            KeepAlive = keepAlive;
            Headers = Guard.NotNull(headers);
        }

        internal string? Header(string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            return Headers.TryGetValue(name, out string? value) ? value : null;
        }
    }
}
