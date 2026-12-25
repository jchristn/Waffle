namespace Waffle.Server.Routes
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using System.Threading.Tasks;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Http;
    using Waffle.Server.Mcp;
    using WatsonWebserver;
    using WatsonWebserver.Core;
    using HttpMethod = WatsonWebserver.Core.HttpMethod;

    /// <summary>
    /// The MCP endpoint. It is not part of the REST interface, so it is not in <see cref="RouteTable"/>, but it uses the same sign-in, limits, metrics and history.
    /// </summary>
    internal static class McpRoutes
    {
        private static readonly List<string> _Errors = new List<string>();
        private static readonly ApiRoute _Post = new ApiRoute("MCP", "POST", McpEndpoint.Path, RoleEnum.Viewer, 200, "Send one message of the Model Context Protocol.", _Errors) { BodyType = typeof(JsonElement) };
        private static readonly ApiRoute _Delete = new ApiRoute("MCP", "DELETE", McpEndpoint.Path, RoleEnum.Viewer, 200, "End an MCP session.", _Errors);

        /// <summary>
        /// Add the routes.
        /// </summary>
        /// <param name="listener">Listener.</param>
        /// <param name="dispatcher">Dispatcher.</param>
        /// <param name="endpoint">Endpoint.</param>
        /// <param name="services">Services.</param>
        public static void Bind(Webserver listener, ApiDispatcher dispatcher, McpEndpoint endpoint, ServerServices services)
        {
            Require.NotNull(listener, nameof(listener));
            Require.NotNull(dispatcher, nameof(dispatcher));
            Require.NotNull(endpoint, nameof(endpoint));
            Require.NotNull(services, nameof(services));
            Func<ApiCall, Task<object?>> handler = async call =>
            {
                string? origin = call.Http.Request.RetrieveHeaderValue("origin");
                if (!String.IsNullOrEmpty(origin) && !ApiDispatcher.IsSameHost(origin, call.Http) && !services.IsOriginAllowed(origin)) throw new ServerException(ErrorCodes.AccessDenied, "Pages from this origin may not use the server. Add it to rest.corsOrigins.");
                return await endpoint.HandleAsync(call).ConfigureAwait(false);
            };
            listener.Routes.PreAuthentication.Static.Add(HttpMethod.POST, McpEndpoint.Path, http => dispatcher.HandleAsync(http, _Post, handler));
            listener.Routes.PreAuthentication.Static.Add(HttpMethod.DELETE, McpEndpoint.Path, http => dispatcher.HandleAsync(http, _Delete, handler));
            // Clients ask for a stream of notifications with GET. There are none, and 405 is how a server says so.
            listener.Routes.PreAuthentication.Static.Add(HttpMethod.GET, McpEndpoint.Path, async http =>
            {
                http.Response.StatusCode = 405;
                http.Response.Headers["Allow"] = "POST, DELETE";
                await http.Response.Send(http.Token).ConfigureAwait(false);
            });
        }
    }
}
