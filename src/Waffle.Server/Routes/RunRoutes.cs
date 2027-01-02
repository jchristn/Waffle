namespace Waffle.Server.Routes
{
    using System.Threading.Tasks;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Runs;
    using Waffle.Server.Http;

    /// <summary>
    /// Planning, starting and controlling runs, and the records of runners.
    /// </summary>
    public static class RunRoutes
    {
        /// <summary>
        /// Bind the handlers.
        /// </summary>
        /// <param name="map">Handlers.</param>
        /// <param name="services">Services.</param>
        public static void Bind(HandlerMap map, ServerServices services)
        {
            Require.NotNull(map, nameof(map));
            Require.NotNull(services, nameof(services));
            RunService runs = services.Runs;
            map.Bind("POST /api/v1/runs/plan", c => runs.PlanAsync(c.Caller, c.Read<RunRequest>(), c.Token));
            map.BindList<RunFilter, Run>("/api/v1/runs", (c, f) => runs.ListAsync(c.Caller, f, c.Token));
            map.Bind("POST /api/v1/runs", c =>
            {
                RunRequest request = c.Read<RunRequest>();
                request.IdempotencyKey ??= Key(c);
                return Created(runs.CreateAsync(c.Caller, request, c.Token));
            });
            map.Bind("GET /api/v1/runs/{id}", c => runs.ReadAsync(c.Caller, c.Id, c.Token));
            map.Bind("GET /api/v1/runs/{id}/request", c => runs.ReadRequestAsync(c.Caller, c.Id, c.Token));
            map.Bind("PATCH /api/v1/runs/{id}", c => runs.UpdateAsync(c.Caller, c.Id, c.Read<RunUpdateRequest>(), c.Token));
            map.BindEmpty("DELETE /api/v1/runs/{id}", c => runs.DeleteAsync(c.Caller, c.Id, c.Token));
            map.Bind("POST /api/v1/runs/{id}/pause", c => runs.PauseAsync(c.Caller, c.Id, c.Token));
            map.Bind("POST /api/v1/runs/{id}/resume", c => runs.ResumeAsync(c.Caller, c.Id, c.Token));
            map.Bind("POST /api/v1/runs/{id}/cancel", c => runs.CancelAsync(c.Caller, c.Id, c.Token));
            map.Bind("POST /api/v1/runs/{id}/clone", c =>
            {
                RunCloneRequest request = c.Read<RunCloneRequest>();
                request.IdempotencyKey ??= Key(c);
                return Created(runs.CloneAsync(c.Caller, c.Id, request, c.Token));
            });
            map.Bind("POST /api/v1/runs/{id}/replay", c =>
            {
                RunReplayRequest request = c.Read<RunReplayRequest>();
                request.IdempotencyKey ??= Key(c);
                return Created(runs.ReplayAsync(c.Caller, c.Id, request, c.Token));
            });
            map.Bind("POST /api/v1/runs/{id}/pin", c => runs.PinAsync(c.Caller, c.Id, true, c.Token));
            map.Bind("DELETE /api/v1/runs/{id}/pin", c => runs.PinAsync(c.Caller, c.Id, false, c.Token));
            map.Bind("GET /api/v1/publishing/status", c => Task.FromResult(services.Publishing.Status(c.Caller)));
            map.Bind("POST /api/v1/runs/{id}/publish", c => services.Publishing.PublishRunAsync(c.Caller, c.Id, c.Read<PublishRunToSaaSRequest>(), c.Token));

            map.BindList<RunnerFilter, Runner>("/api/v1/runners", (c, f) => services.Runners.ListAsync(c.Caller, f, c.Token));
            map.Bind("GET /api/v1/runners/{id}", c => services.Runners.ReadAsync(c.Caller, c.Id, c.Token));
            map.BindList<RunnerEventFilter, RunnerEvent>("/api/v1/runners/{id}/events", (c, f) => services.Runners.ListEventsAsync(c.Caller, c.Id, f, c.Token));
            map.BindList<RunnerEnrollmentFilter, RunnerEnrollment>("/api/v1/runner-enrollments", (c, f) => services.Runners.ListEnrollmentsAsync(c.Caller, f, c.Token));
            map.Bind("POST /api/v1/runner-enrollments/redeem", c => services.Runners.RedeemAsync(c.Read<RunnerRedeemRequest>(), c.Info, c.Token));
            map.Bind("POST /api/v1/runner-enrollments", c => services.Runners.EnrollAsync(c.Caller, c.Read<RunnerEnrollmentRequest>(), c.Token));
            map.Bind("POST /api/v1/runners/{id}/revoke", c => services.Runners.RevokeAsync(c.Caller, c.Id, c.Token));
            map.BindEmpty("DELETE /api/v1/runners/{id}", c => services.Runners.DeleteAsync(c.Caller, c.Id, c.Token));
        }

        private static string? Key(ApiCall call)
        {
            return call.Http.Request.RetrieveHeaderValue("idempotency-key");
        }

        private static async Task<object?> Created(Task<RunCreated> creating)
        {
            RunCreated ret = await creating.ConfigureAwait(false);
            return ret.Repeated ? new ApiStatus(200, ret.Run) : ret.Run;
        }
    }
}
