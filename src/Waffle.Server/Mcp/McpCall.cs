namespace Waffle.Server.Mcp
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Database;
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
            return RequestReader.Read<T>(ServerJson.ToElement(body));
        }

        /// <summary>
        /// Build a request from the arguments that were given. For a tool whose arguments do not all go with every choice.
        /// </summary>
        /// <typeparam name="T">Type of the request.</typeparam>
        /// <param name="choice">Argument that decides which others go with it.</param>
        /// <param name="own">Parameters that the tool reads itself.</param>
        /// <returns>Request.</returns>
        /// <exception cref="ServerException"><c>validationFailed</c> when an argument does not go with the choice.</exception>
        public T ToGiven<T>(string choice, params string[] own) where T : class, new()
        {
            Require.NotNull(choice, nameof(choice));
            Require.NotNull(own, nameof(own));
            Dictionary<string, PropertyInfo> properties = QueryBinder.Properties(typeof(T));
            ServerException error = new ServerException(ErrorCodes.ValidationFailed, "Some arguments of " + Tool.Name + " do not go together.");
            JsonObject body = new JsonObject();
            foreach (McpParameter parameter in Tool.Parameters.Where(p => p.Name != Known(choice) && !own.Contains(p.Name, StringComparer.Ordinal) && Arguments[p.Name] != null))
            {
                if (properties.ContainsKey(parameter.Name)) body[parameter.Name] = Arguments[parameter.Name]!.DeepClone();
                else error.Field(parameter.Name, "invalid", "`" + parameter.Name + "` does not go with " + choice + " " + Text(choice) + ".");
            }
            if (error.Fields.Count > 0) throw error;
            return RequestReader.Read<T>(ServerJson.ToElement(body));
        }

        /// <summary>
        /// Refuse unless the caller confirmed. A tool calls it after it read what it is about to change, so that the error can name it.
        /// </summary>
        /// <param name="expected">Text that <c>confirm</c> must have.</param>
        /// <param name="effect">What would happen, such as <c>delete the judge Strict</c>.</param>
        /// <exception cref="ServerException"><c>validationFailed</c> for <c>confirm</c>.</exception>
        public void Confirm(string expected, string effect)
        {
            Require.NotBlank(expected, nameof(expected));
            Require.NotBlank(effect, nameof(effect));
            if (String.Equals(Text("confirm"), expected, StringComparison.Ordinal)) return;
            throw ServerException.Invalid("confirm", "invalid", "Nothing was changed. This would " + effect + ". Ask the user. If they agree, call the tool again with `confirm` set to " + expected + ".");
        }

        /// <summary>
        /// The caller, limited to the tenant that a system administrator named in <c>tenantId</c>.
        /// </summary>
        /// <returns>Caller.</returns>
        /// <exception cref="ServerException"><c>tenantNotFound</c>.</exception>
        public async Task<Caller> InTenantAsync()
        {
            string? tenantId = Text("tenantId");
            if (String.IsNullOrWhiteSpace(tenantId)) return Caller;
            Caller ret = Caller.InTenant(tenantId);
            if (Caller.IsSystemAdministrator && await Services.Database.Tenants.ReadAsync(TenantScope.All, tenantId, Token).ConfigureAwait(false) == null) throw new ServerException(ErrorCodes.TenantNotFound, "No such tenant.");
            return ret;
        }

        private string Known(string name)
        {
            Require.NotBlank(name, nameof(name));
            return Tool.Parameters.Any(p => p.Name == name) ? name : throw new InvalidOperationException("The tool " + Tool.Name + " has no parameter " + name + ".");
        }
    }
}
