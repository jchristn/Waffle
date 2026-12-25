namespace Test.Shared.Server.Docs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Server.Http;
    using Waffle.Server.Mcp;

    /// <summary>
    /// One request of the Postman collection. The same request is played against a server to test it and to get the
    /// examples of the documents.
    /// </summary>
    internal sealed class ApiStep
    {
        private readonly List<string> _Needs = new List<string>();
        private readonly Dictionary<string, string> _Saves = new Dictionary<string, string>();
        private readonly List<string> _EndStates = new List<string>();
        private List<int> _Statuses = new List<int>();

        /// <summary>Folder in the collection. A slash separates levels.</summary>
        public string Folder { get; }

        /// <summary>Name, unique in the folder.</summary>
        public string Name { get; }

        /// <summary>HTTP method.</summary>
        public string Method { get; }

        /// <summary>Path and query with variables, such as <c>/api/v1/runs/{{runId}}</c>.</summary>
        public string Url { get; }

        /// <summary>Body with variables. Null for none.</summary>
        public string? Body { get; private set; } = null;

        /// <summary>File name for a body that is a file. Null for none.</summary>
        public string? File { get; private set; } = null;

        /// <summary>What a reader should know beside the description of the route. Default empty.</summary>
        public string Note { get; private set; } = "";

        /// <summary>
        /// <c>session</c> (default), <c>none</c>, <c>user</c> for the user that the collection creates, or <c>key</c> for a credential.
        /// </summary>
        public string Auth { get; private set; } = "session";

        /// <summary>Route in the server. Null for an MCP request.</summary>
        public ApiRoute? Route { get; }

        /// <summary>MCP tool this calls. Null for none.</summary>
        public McpTool? Tool { get; private set; } = null;

        /// <summary>Statuses that are right. The first is the usual one.</summary>
        public IReadOnlyList<int> Statuses
        {
            get { return _Statuses; }
        }

        /// <summary>Variable to the place of its value in the response, such as <c>objects[0].id</c> or <c>header:name</c>.</summary>
        public IReadOnlyDictionary<string, string> Saves
        {
            get { return _Saves; }
        }

        /// <summary>Variables that a new server may not have a value for. Without one the request answers 404.</summary>
        public IReadOnlyList<string> Needs
        {
            get { return _Needs; }
        }

        /// <summary>States that end the waiting. Empty sends the request once.</summary>
        public IReadOnlyList<string> EndStates
        {
            get { return _EndStates; }
        }

        /// <summary>Place of the state in the response.</summary>
        public string StatePath
        {
            get { return Tool == null ? "state" : "result.structuredContent.state"; }
        }

        /// <summary>Whether the response is a page of a list.</summary>
        public bool IsList { get; private set; } = false;

        /// <summary>Whether the request only runs when the variable <c>allowRestart</c> is true.</summary>
        public bool Guarded { get; private set; } = false;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="folder">Folder.</param>
        /// <param name="name">Name.</param>
        /// <param name="method">HTTP method.</param>
        /// <param name="url">Path and query.</param>
        public ApiStep(string folder, string name, string method, string url)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(folder);
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ArgumentException.ThrowIfNullOrWhiteSpace(method);
            ArgumentException.ThrowIfNullOrWhiteSpace(url);
            Folder = folder;
            Name = name;
            Method = method;
            Url = url;
            if (url != McpEndpoint.Path)
            {
                Route = RouteOf(method, url) ?? throw new ArgumentException("No route answers " + method + " " + url + ".", nameof(url));
                _Statuses.Add(Route.Status);
                IsList = Route.ResponseType != null && Route.ResponseType.IsGenericType;
            }
            else
            {
                _Statuses.Add(200);
            }
        }

        /// <summary>
        /// Find the route that answers a request. Routes without a variable segment win.
        /// </summary>
        /// <param name="method">HTTP method.</param>
        /// <param name="url">Path and query.</param>
        /// <returns>Route, or null.</returns>
        public static ApiRoute? RouteOf(string method, string url)
        {
            ArgumentNullException.ThrowIfNull(method);
            ArgumentNullException.ThrowIfNull(url);
            string[] parts = url.Split('?')[0].Split('/');
            return RouteTable.All.Where(r => r.Method == method && Matches(r.Path.Split('/'), parts)).OrderBy(r => r.Path.Count(c => c == '{')).FirstOrDefault();
        }

        /// <summary>
        /// Key of a route.
        /// </summary>
        /// <param name="route">Route.</param>
        /// <returns>Method and path.</returns>
        public static string Key(ApiRoute route)
        {
            ArgumentNullException.ThrowIfNull(route);
            return route.Method + " " + route.Path;
        }

        /// <summary>Send a JSON body.</summary>
        /// <param name="body">JSON with variables.</param>
        /// <returns>This step.</returns>
        public ApiStep Send(string body)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(body);
            Body = body;
            return this;
        }

        /// <summary>Send a file.</summary>
        /// <param name="file">File name.</param>
        /// <returns>This step.</returns>
        public ApiStep Upload(string file)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(file);
            File = file;
            return this;
        }

        /// <summary>Save a value of the response.</summary>
        /// <param name="variable">Variable.</param>
        /// <param name="path">Place in the response.</param>
        /// <returns>This step.</returns>
        public ApiStep Save(string variable, string path)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(variable);
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            _Saves[variable] = path;
            return this;
        }

        /// <summary>Set the statuses that are right.</summary>
        /// <param name="statuses">Statuses, the usual one first.</param>
        /// <returns>This step.</returns>
        public ApiStep Expect(params int[] statuses)
        {
            ArgumentNullException.ThrowIfNull(statuses);
            if (statuses.Length < 1 || statuses.Any(s => s < 100 || s > 599)) throw new ArgumentOutOfRangeException(nameof(statuses));
            _Statuses = statuses.ToList();
            return this;
        }

        /// <summary>Say more about it. A second text follows the first.</summary>
        /// <param name="note">Text.</param>
        /// <returns>This step.</returns>
        public ApiStep Say(string note)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(note);
            Note = Note.Length < 1 ? note : Note + " " + note;
            return this;
        }

        /// <summary>Sign in differently.</summary>
        /// <param name="auth"><c>none</c>, <c>user</c> or <c>key</c>.</param>
        /// <returns>This step.</returns>
        public ApiStep As(string auth)
        {
            if (auth != "none" && auth != "user" && auth != "key") throw new ArgumentOutOfRangeException(nameof(auth));
            Auth = auth;
            return this;
        }

        /// <summary>Name a variable that a new server may not have a value for.</summary>
        /// <param name="variable">Variable.</param>
        /// <returns>This step.</returns>
        public ApiStep Need(string variable)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(variable);
            _Needs.Add(variable);
            return this;
        }

        /// <summary>Repeat until the state has one of these values.</summary>
        /// <param name="states">States.</param>
        /// <returns>This step.</returns>
        public ApiStep Until(params string[] states)
        {
            ArgumentNullException.ThrowIfNull(states);
            if (states.Length < 1) throw new ArgumentOutOfRangeException(nameof(states));
            _EndStates.AddRange(states);
            return this;
        }

        /// <summary>Only run it when the user allows it.</summary>
        /// <returns>This step.</returns>
        public ApiStep Guard()
        {
            Guarded = true;
            return this;
        }

        /// <summary>Name the MCP tool it calls.</summary>
        /// <param name="tool">Tool.</param>
        /// <returns>This step.</returns>
        public ApiStep Call(McpTool tool)
        {
            ArgumentNullException.ThrowIfNull(tool);
            Tool = tool;
            return this;
        }

        /// <summary>
        /// Variables used in a text.
        /// </summary>
        /// <param name="text">Text. Null has none.</param>
        /// <returns>Names, without those that Postman makes itself.</returns>
        public static IEnumerable<string> Variables(string? text)
        {
            return Regex.Matches(text ?? "", @"\{\{([^{}$]+)\}\}").Select(m => m.Groups[1].Value).Distinct();
        }

        private static bool Matches(string[] route, string[] parts)
        {
            return route.Length == parts.Length && route.Zip(parts).All(p => p.First == p.Second || (p.First.StartsWith('{') && p.Second.Length > 0));
        }
    }
}
