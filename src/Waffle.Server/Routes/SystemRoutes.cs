namespace Waffle.Server.Routes
{
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Threading.Tasks;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Services;
    using Waffle.Server.Http;

    /// <summary>
    /// Health, metrics, server info, settings and sign-in.
    /// </summary>
    public static class SystemRoutes
    {
        /// <summary>
        /// Bind the handlers.
        /// </summary>
        /// <param name="map">Handlers.</param>
        /// <param name="server">Server.</param>
        public static void Bind(HandlerMap map, WaffleServer server)
        {
            Require.NotNull(map, nameof(map));
            Require.NotNull(server, nameof(server));
            ServerServices services = server.Services;
            map.Bind("GET /health", call => Task.FromResult(new HealthResponse { Status = "healthy" }));
            map.Bind("GET /ready", async call =>
            {
                HealthResponse ret = await services.CheckAsync(call.Token).ConfigureAwait(false);
                return ret.Status == "ready" ? ret : new ApiStatus(503, ret);
            });
            map.Bind("GET /metrics", call =>
            {
                if (!services.Settings.Current.Metrics.Enabled) throw new ServerException(ErrorCodes.RouteNotFound, "Metrics are turned off.");
                return Task.FromResult<object?>(ApiContent.From(Encoding.UTF8.GetBytes(server.RenderMetrics()), "text/plain; version=0.0.4; charset=utf-8"));
            });
            map.Bind("GET /api/v1/server/info", call => services.InfoAsync(server, call.Caller, call.Token));
            map.Bind("GET /api/v1/settings", call => Task.FromResult(services.Settings.Describe()));
            map.Bind("PUT /api/v1/settings", call => services.UpdateSettingsAsync(call.Caller, call.Read<SettingsUpdateRequest>(), call.Token));
            map.Bind("POST /api/v1/server/restart", call => services.RestartAsync(server, call.Caller, call.Token));

            map.Bind("GET /api/v1/auth/options", call => services.Auth.OptionsAsync(call.Token));
            map.Bind("POST /api/v1/auth/login", call => services.Auth.LoginAsync(call.Read<LoginRequest>(), call.Info, call.Token));
            map.BindEmpty("POST /api/v1/auth/logout", call => services.Auth.LogoutAsync(call.Caller, call.Token));
            map.Bind("GET /api/v1/auth/me", call => Task.FromResult(AuthService.Describe(call.Caller)));
            map.BindEmpty("POST /api/v1/auth/password", call => services.Auth.ChangePasswordAsync(call.Caller, call.Read<PasswordChangeRequest>(), call.Token));
        }
    }
}
