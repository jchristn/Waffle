namespace Test.Shared.Server.Support
{
    using System;
    using System.Collections.Generic;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Calls the server under test over HTTP as one caller.
    /// </summary>
    public sealed class ApiClient
    {
        private static readonly HttpClient _Http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(100) };

        /// <summary>
        /// Headers sent with every request.
        /// </summary>
        public Dictionary<string, string> Headers { get; } = new Dictionary<string, string>();

        /// <summary>
        /// Address of the server.
        /// </summary>
        public string BaseUrl { get; }

        /// <summary>
        /// Session token, or null.
        /// </summary>
        public string? Token { get; }

        /// <summary>
        /// Id of the signed-in user.
        /// </summary>
        public string UserId { get; init; } = "";

        /// <summary>
        /// Tenant of the signed-in user.
        /// </summary>
        public string TenantId { get; init; } = "";

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="baseUrl">Address of the server.</param>
        /// <param name="token">Session token, or null for no credentials.</param>
        public ApiClient(string baseUrl, string? token = null)
        {
            BaseUrl = baseUrl ?? throw new ArgumentNullException(nameof(baseUrl));
            Token = token;
            if (token != null) Headers["authorization"] = "Bearer " + token;
        }

        /// <summary>
        /// Sign in.
        /// </summary>
        /// <param name="baseUrl">Address of the server.</param>
        /// <param name="email">Email address.</param>
        /// <param name="password">Password.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Client with a session.</returns>
        public static async Task<ApiClient> LoginAsync(string baseUrl, string email, string password, CancellationToken token)
        {
            ApiReply reply = await new ApiClient(baseUrl).SendAsync("POST", "/api/v1/auth/login", new { email, password }, token).ConfigureAwait(false);
            LoginResponse login = reply.Expect(200).As<LoginResponse>();
            return new ApiClient(baseUrl, login.Token) { UserId = login.User.Id, TenantId = login.Tenant.Id };
        }

        /// <summary>
        /// Send a request.
        /// </summary>
        /// <param name="method">HTTP method.</param>
        /// <param name="path">Path and query.</param>
        /// <param name="body">Object to send as JSON, text to send as it is, bytes, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Reply.</returns>
        public async Task<ApiReply> SendAsync(string method, string path, object? body, CancellationToken token)
        {
            using HttpRequestMessage request = new HttpRequestMessage(new HttpMethod(method), BaseUrl + path);
            if (body is byte[] bytes)
            {
                request.Content = new ByteArrayContent(bytes);
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            }
            else if (body != null)
            {
                request.Content = new StringContent(body as string ?? ServerJson.Serialize(body), Encoding.UTF8, "application/json");
            }
            foreach (KeyValuePair<string, string> header in Headers) request.Headers.TryAddWithoutValidation(header.Key, header.Value);
            using HttpResponseMessage response = await _Http.SendAsync(request, token).ConfigureAwait(false);
            return new ApiReply(method + " " + path, response, await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false));
        }

        /// <summary>
        /// Send a GET request.
        /// </summary>
        /// <param name="path">Path and query.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Reply.</returns>
        public Task<ApiReply> GetAsync(string path, CancellationToken token)
        {
            return SendAsync("GET", path, null, token);
        }

        /// <summary>
        /// Send a POST request.
        /// </summary>
        /// <param name="path">Path and query.</param>
        /// <param name="body">Body.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Reply.</returns>
        public Task<ApiReply> PostAsync(string path, object? body, CancellationToken token)
        {
            return SendAsync("POST", path, body, token);
        }

        /// <summary>
        /// Send a PUT request.
        /// </summary>
        /// <param name="path">Path and query.</param>
        /// <param name="body">Body.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Reply.</returns>
        public Task<ApiReply> PutAsync(string path, object? body, CancellationToken token)
        {
            return SendAsync("PUT", path, body, token);
        }

        /// <summary>
        /// Send a DELETE request.
        /// </summary>
        /// <param name="path">Path and query.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Reply.</returns>
        public Task<ApiReply> DeleteAsync(string path, CancellationToken token)
        {
            return SendAsync("DELETE", path, null, token);
        }
    }
}
