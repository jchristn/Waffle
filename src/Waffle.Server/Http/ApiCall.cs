namespace Waffle.Server.Http
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Services;
    using WatsonWebserver.Core;

    /// <summary>
    /// One request, as a handler sees it.
    /// </summary>
    public sealed class ApiCall
    {
        private readonly Caller? _Caller;

        /// <summary>
        /// Route.
        /// </summary>
        public ApiRoute Route { get; }

        /// <summary>
        /// Watson context.
        /// </summary>
        public HttpContextBase Http { get; }

        /// <summary>
        /// Where the call came from.
        /// </summary>
        public RequestInfo Info { get; }

        /// <summary>
        /// Decoded query parameters.
        /// </summary>
        public IReadOnlyDictionary<string, string> Query { get; }

        /// <summary>
        /// Body. Empty when there is none.
        /// </summary>
        public byte[] Body { get; }

        /// <summary>
        /// Cancelled when the client goes away or the server stops.
        /// </summary>
        public CancellationToken Token { get; }

        /// <summary>
        /// Caller.
        /// </summary>
        /// <exception cref="InvalidOperationException">The route needs no sign-in.</exception>
        public Caller Caller
        {
            get { return _Caller ?? throw new InvalidOperationException("The route " + Route.Key + " has no caller."); }
        }

        /// <summary>
        /// The <c>id</c> in the path.
        /// </summary>
        public string Id
        {
            get { return Parameter("id"); }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="route">Route.</param>
        /// <param name="http">Watson context.</param>
        /// <param name="info">Where the call came from.</param>
        /// <param name="caller">Caller, or null.</param>
        /// <param name="query">Query parameters.</param>
        /// <param name="body">Body.</param>
        /// <param name="token">Cancellation token.</param>
        public ApiCall(ApiRoute route, HttpContextBase http, RequestInfo info, Caller? caller, IReadOnlyDictionary<string, string> query, byte[] body, CancellationToken token)
        {
            Route = Require.NotNull(route, nameof(route));
            Http = Require.NotNull(http, nameof(http));
            Info = Require.NotNull(info, nameof(info));
            Query = Require.NotNull(query, nameof(query));
            Body = Require.NotNull(body, nameof(body));
            _Caller = caller;
            Token = token;
        }

        /// <summary>
        /// A path parameter.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <returns>Decoded value.</returns>
        public string Parameter(string name)
        {
            Require.NotNull(name, nameof(name));
            return Uri.UnescapeDataString(Http.Request.Url.Parameters[Require.NotBlank(name, nameof(name))] ?? "");
        }

        /// <summary>
        /// The JSON body. An empty body counts as an empty object.
        /// </summary>
        /// <typeparam name="T">Type.</typeparam>
        /// <returns>Request.</returns>
        /// <exception cref="ServerException"><c>invalidJson</c>.</exception>
        public T Read<T>() where T : class, new()
        {
            if (Body.Length < 1) return new T();
            try
            {
                return JsonSerializer.Deserialize<T>(Body, ServerJson.Options) ?? throw new ServerException(ErrorCodes.InvalidJson, "The body must be a JSON object.");
            }
            catch (JsonException e)
            {
                throw new ServerException(ErrorCodes.InvalidJson, "The body is not valid JSON for this request" + (String.IsNullOrEmpty(e.Path) ? "." : " at " + e.Path + "."), null, null, e).With("path", e.Path);
            }
        }

        /// <summary>
        /// The filter of a list: from the query for GET and DELETE, from the body for POST.
        /// </summary>
        /// <typeparam name="T">Type.</typeparam>
        /// <returns>Filter.</returns>
        public T Filter<T>() where T : class, new()
        {
            if (Route.Method != "POST") return (T)QueryBinder.Bind(typeof(T), Query);
            foreach (string name in Query.Keys) if (name != QueryBinder.TenantParameter) throw ServerException.Invalid(name, "unknown", "Send the filter in the body.");
            return Read<T>();
        }

        /// <summary>
        /// The body as text.
        /// </summary>
        /// <returns>Text.</returns>
        public string Text()
        {
            return Encoding.UTF8.GetString(Body);
        }
    }
}
