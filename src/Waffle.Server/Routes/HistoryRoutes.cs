namespace Waffle.Server.Routes
{
    using Waffle.Server.Core;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Http;

    /// <summary>
    /// Request history.
    /// </summary>
    public static class HistoryRoutes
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
            map.BindList<RequestHistoryEntryFilter, RequestHistoryEntry>("/api/v1/request-history", (c, f) => services.History.ListAsync(c.Caller, f, c.Token));
            map.Bind("GET /api/v1/request-history/summary", c => services.History.SummarizeAsync(c.Caller, c.Filter<RequestHistorySummaryQuery>(), c.Token));
            map.Bind("GET /api/v1/request-history/{id}", c => services.History.ReadAsync(c.Caller, c.Id, c.Token));
            map.BindEmpty("DELETE /api/v1/request-history/{id}", c => services.History.DeleteAsync(c.Caller, c.Id, c.Token));
            map.Bind("DELETE /api/v1/request-history", c => services.History.DeleteManyAsync(c.Caller, c.Filter<RequestHistoryEntryFilter>(), c.Token));
        }
    }
}
