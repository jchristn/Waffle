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
            map.Bind("PUT /api/v1/settings", async call =>
            {
                SettingsUpdateRequest request = call.Read<SettingsUpdateRequest>();
                if (request.Values == null || request.Values.Count < 1) throw ServerException.Invalid("values", "required", "Send at least one setting.");
                List<string> changed = await services.Settings.UpdateAsync(request.Values, call.Token).ConfigureAwait(false);
                services.ApplySettings();
                if (changed.Count > 0)
                {
                    string names = string.Join(", ", changed);
                    await services.Audit.RecordAsync(call.Caller, "settingsChanged", "settings", null, names, names).ConfigureAwait(false);
                    services.Events.Publish("settings.updated", null, null, new Dictionary<string, List<string>> { { "names", changed } }, Core.Enums.RoleEnum.SystemAdministrator);
                }
                return services.Settings.Describe();
            });
            map.Bind("POST /api/v1/server/restart", async call =>
            {
                await services.Audit.RecordAsync(call.Caller, "restartRequested").ConfigureAwait(false);
                server.RequestRestart();
                return new HealthResponse { Status = "restarting" };
            });

            map.Bind("GET /api/v1/auth/options", call => services.Auth.OptionsAsync(call.Token));
            map.Bind("POST /api/v1/auth/login", call => services.Auth.LoginAsync(call.Read<LoginRequest>(), call.Info, call.Token));
            map.BindEmpty("POST /api/v1/auth/logout", call => services.Auth.LogoutAsync(call.Caller, call.Token));
            map.Bind("GET /api/v1/auth/me", call => Task.FromResult(AuthService.Describe(call.Caller)));
            map.BindEmpty("POST /api/v1/auth/password", call => services.Auth.ChangePasswordAsync(call.Caller, call.Read<PasswordChangeRequest>(), call.Token));
        }
    }
}
