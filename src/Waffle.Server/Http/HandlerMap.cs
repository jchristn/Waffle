namespace Waffle.Server.Http
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Binds handlers to the routes of <see cref="RouteTable"/>.
    /// </summary>
    public sealed class HandlerMap
    {
        private readonly Dictionary<string, Func<ApiCall, Task<object?>>> _Handlers = new Dictionary<string, Func<ApiCall, Task<object?>>>();

        /// <summary>
        /// Bind a handler.
        /// </summary>
        /// <param name="key">Method and path.</param>
        /// <param name="handler">Handler. It returns the response body, an <see cref="ApiContent"/>, an <see cref="ApiStatus"/>, or null for no body.</param>
        public void Bind(string key, Func<ApiCall, Task<object?>> handler)
        {
            Require.NotNull(key, nameof(key));
            Require.NotNull(handler, nameof(handler));
            if (RouteTable.All.All(r => r.Key != key)) throw new InvalidOperationException("There is no route " + key + ".");
            _Handlers.Add(key, handler);
        }

        /// <summary>
        /// Bind a handler that returns a record.
        /// </summary>
        /// <typeparam name="T">Response type.</typeparam>
        /// <param name="key">Method and path.</param>
        /// <param name="handler">Handler.</param>
        public void Bind<T>(string key, Func<ApiCall, Task<T>> handler) where T : class
        {
            Require.NotNull(key, nameof(key));
            Require.NotNull(handler, nameof(handler));
            Bind(key, async call => (object?)await handler(call).ConfigureAwait(false));
        }

        /// <summary>
        /// Bind a handler that returns nothing.
        /// </summary>
        /// <param name="key">Method and path.</param>
        /// <param name="handler">Handler.</param>
        public void BindEmpty(string key, Func<ApiCall, Task> handler)
        {
            Require.NotNull(key, nameof(key));
            Require.NotNull(handler, nameof(handler));
            Bind(key, async call =>
            {
                await handler(call).ConfigureAwait(false);
                return null;
            });
        }

        /// <summary>
        /// Bind the GET and POST form of a list.
        /// </summary>
        /// <typeparam name="TFilter">Filter type.</typeparam>
        /// <typeparam name="TItem">Record type.</typeparam>
        /// <param name="path">Path of the GET form.</param>
        /// <param name="handler">Handler.</param>
        public void BindList<TFilter, TItem>(string path, Func<ApiCall, TFilter, Task<EnumerationResult<TItem>>> handler) where TFilter : class, new() where TItem : class
        {
            Require.NotNull(path, nameof(path));
            Require.NotNull(handler, nameof(handler));
            Bind("GET " + path, call => handler(call, call.Filter<TFilter>()));
            Bind("POST " + path + "/enumerate", call => handler(call, call.Filter<TFilter>()));
        }

        /// <summary>
        /// Find the handler of a route.
        /// </summary>
        /// <param name="route">Route.</param>
        /// <returns>Handler, or null.</returns>
        public Func<ApiCall, Task<object?>>? Find(ApiRoute route)
        {
            Require.NotNull(route, nameof(route));
            return _Handlers.GetValueOrDefault(route.Key);
        }
    }
}
