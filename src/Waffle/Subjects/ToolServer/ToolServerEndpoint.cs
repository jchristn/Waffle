namespace Waffle.Subjects.ToolServer
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Where a harness finds the simulated tools of a case during one episode: an MCP server with streamable HTTP on
    /// 127.0.0.1 that Waffle runs for the trial. It takes the token either as Authorization: Bearer on <see cref="Url"/>, or
    /// as the last part of <see cref="UrlWithToken"/> for a harness that cannot send headers. The token is valid for one
    /// episode only.
    /// </summary>
    public class ToolServerEndpoint
    {
        /// <summary>
        /// Name to give the server in the configuration of a harness. Letters only, because harnesses rewrite other characters
        /// in the prefix that they put before the names of the tools.
        /// </summary>
        public const string ServerName = "casetools";

        /// <summary>
        /// Environment variable that the built-in adapters use to pass the token.
        /// </summary>
        public const string TokenVariable = "CASETOOLS_TOKEN";

        private readonly List<string> _ToolNames;

        /// <summary>
        /// Address of the server, without the token. Needs the header Authorization: Bearer with the token.
        /// </summary>
        public string Url { get; }

        /// <summary>
        /// The secret that a request has to carry.
        /// </summary>
        public string Token { get; }

        /// <summary>
        /// Address that holds the token, and is a secret itself. Needs no header.
        /// </summary>
        public string UrlWithToken
        {
            get { return Url + "/" + Token; }
        }

        /// <summary>
        /// Names of the tools, as the case defines them.
        /// </summary>
        public IReadOnlyList<string> ToolNames
        {
            get { return _ToolNames; }
        }

        /// <summary>
        /// Instantiate the endpoint.
        /// </summary>
        /// <param name="url">Address without the token: absolute, with http and a loopback host.</param>
        /// <param name="token">Token. Not blank.</param>
        /// <param name="toolNames">Names of the tools. Not null, without nulls.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException">The address is not a local one, or the token is blank.</exception>
        public ToolServerEndpoint(string url, string token, IEnumerable<string> toolNames)
        {
            ArgumentNullException.ThrowIfNull(url);
            ArgumentException.ThrowIfNullOrWhiteSpace(token);
            Uri? parsed;
            if (!Uri.TryCreate(url, UriKind.Absolute, out parsed) || parsed.Scheme != Uri.UriSchemeHttp || !parsed.IsLoopback)
                throw new ArgumentException("The address of a tool server must be an http address of this computer.", nameof(url));
            _ToolNames = new List<string>(Guard.NoNulls(toolNames, nameof(toolNames)));
            Url = url.TrimEnd('/');
            Token = token;
        }
    }
}
