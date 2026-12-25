namespace Waffle.Server.Mcp
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Services;
    using Waffle.Server.Http;

    /// <summary>
    /// One call of a tool: who calls, with which arguments.
    /// </summary>
    internal sealed class McpCall
    {
        /// <summary>
        /// Server.
        /// </summary>
        public WaffleServer Server { get; }

        /// <summary>
        /// Services shared with the REST interface.
        /// </summary>
        public ServerServices Services
        {
            get { return Server.Services; }
        }

        /// <summary>
        /// Tool.
        /// </summary>
        public McpTool Tool { get; }

        /// <summary>
        /// Caller.
        /// </summary>
        public Caller Caller { get; }

        /// <summary>
        /// Arguments that passed the checks, with defaults.
        /// </summary>
        public JsonObject Arguments { get; }

        /// <summary>
        /// Cancelled when the client goes away or the server stops.
        /// </summary>
        public CancellationToken Token { get; }

        /// <summary>
        /// Create a call.
        /// </summary>
        /// <param name="server">Server.</param>
        /// <param name="tool">Tool.</param>
        /// <param name="caller">Caller.</param>
        /// <param name="arguments">Checked arguments.</param>
        /// <param name="token">Cancellation token.</param>
        public McpCall(WaffleServer server, McpTool tool, Caller caller, JsonObject arguments, CancellationToken token)
        {
            Server = Require.NotNull(server, nameof(server));
            Tool = Require.NotNull(tool, nameof(tool));
            Caller = Require.NotNull(caller, nameof(caller));
            Arguments = Require.NotNull(arguments, nameof(arguments));
            Token = token;
        }

        /// <summary>
        /// Text argument.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <returns>Value, or null when it was left out.</returns>
        public string? Text(string name)
        {
            Require.NotNull(name, nameof(name));
            return Arguments[Known(name)]?.GetValue<string>();
        }

        /// <summary>
        /// Text argument that is always there.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <returns>Value.</returns>
        public string Id(string name)
        {
            Require.NotNull(name, nameof(name));
            return Text(name) ?? throw new InvalidOperationException("The parameter " + name + " is not required.");
        }

        /// <summary>
        /// Whole number that is always there.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <returns>Value.</returns>
        public long Whole(string name)
        {
            Require.NotNull(name, nameof(name));
            return Arguments[Known(name)]?.GetValue<long>() ?? throw new InvalidOperationException("The parameter " + name + " has no default.");
        }

        /// <summary>
        /// Whether a flag is set.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <returns>Value, false when it was left out.</returns>
        public bool Flag(string name)
        {
            Require.NotNull(name, nameof(name));
            return Arguments[Known(name)]?.GetValue<bool>() ?? false;
        }

        /// <summary>
        /// Turn the arguments into a request or filter of the REST interface.
        /// </summary>
        /// <typeparam name="T">Request or filter.</typeparam>
        /// <param name="own">Parameters that the tool reads itself and the request does not have.</param>
        /// <returns>Request or filter.</returns>
        public T To<T>(params string[] own) where T : class, new()
        {
            Require.NotNull(own, nameof(own));
            Dictionary<string, PropertyInfo> properties = QueryBinder.Properties(typeof(T));
            JsonObject body = new JsonObject();
            foreach (McpParameter parameter in Tool.Parameters.Where(p => !own.Contains(p.Name, StringComparer.Ordinal)))
            {
                // A parameter nobody reads would look like a filter that matches everything.
                if (!properties.ContainsKey(parameter.Name)) throw new InvalidOperationException("Nothing reads the parameter " + parameter.Name + " of " + Tool.Name + ".");
                if (Arguments[parameter.Name] != null) body[parameter.Name] = Arguments[parameter.Name]!.DeepClone();
            }
            try
            {
                return body.Deserialize<T>(ServerJson.Options) ?? new T();
            }
            catch (JsonException e)
            {
                throw new ServerException(ErrorCodes.InvalidJson, "The arguments cannot be read" + (String.IsNullOrEmpty(e.Path) ? "." : " at " + e.Path + "."), null, null, e).With("path", e.Path);
            }
        }

        private string Known(string name)
        {
            Require.NotBlank(name, nameof(name));
            return Tool.Parameters.Any(p => p.Name == name) ? name : throw new InvalidOperationException("The tool " + Tool.Name + " has no parameter " + name + ".");
        }
    }
}
