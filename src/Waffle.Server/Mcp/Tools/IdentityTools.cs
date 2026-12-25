namespace Waffle.Server.Mcp.Tools
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Threading.Tasks;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Services;

    /// <summary>
    /// Tools about the caller and the server.
    /// </summary>
    internal static class IdentityTools
    {
        private const string _Group = "Identity and status";

        /// <summary>
        /// Every tool of the group.
        /// </summary>
        /// <returns>Tools.</returns>
        public static IEnumerable<McpTool> All()
        {
            yield return new McpTool(_Group, "waffle_whoami", "Who am I", RoleEnum.Viewer,
                "Returns the signed-in user, tenant, role and expiry, whether captured content may be read, and the tools this role cannot call. Call it first when a tool is missing or access is denied.",
                Array.Empty<McpParameter>(), call =>
                {
                    JsonObject ret = McpShape.Object(AuthService.Describe(call.Caller));
                    ret["unavailableTools"] = new JsonArray(McpToolTable.All.Where(t => !call.Caller.Allows(t.Role)).Select(t => (JsonNode?)new JsonObject { ["name"] = t.Name, ["requiredRole"] = ServerJson.EnumText(t.Role) }).ToArray());
                    return Task.FromResult(ret);
                });
            yield return new McpTool(_Group, "waffle_get_server_info", "Server information", RoleEnum.Viewer,
                "Returns the version, start time, active and queued runs, content storage use and whether the server itself can run evaluations. When serverExecutorAvailable is false, a run needs a connected runner.",
                Array.Empty<McpParameter>(), async call => McpShape.Object(await call.Services.InfoAsync(call.Server, call.Caller, call.Token).ConfigureAwait(false)));
        }
    }
}
