namespace Waffle.Runner.Enrollment
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Runner.Link;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Exchanges a one-time token for a credential. Thread safe.
    /// </summary>
    public class RunnerEnroller
    {
        private const int _MaxResponseBytes = 65536;
        private readonly HttpMessageHandler? _Handler;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="handler">HTTP handler, or null for one that follows no redirects. A handler given here is not disposed.</param>
        public RunnerEnroller(HttpMessageHandler? handler = null)
        {
            _Handler = handler;
        }

        /// <summary>
        /// Enroll this computer.
        /// </summary>
        /// <param name="address">Server. Not null.</param>
        /// <param name="allowInsecure">Whether the user accepted a server without TLS; stored with the credential.</param>
        /// <param name="oneTimeToken">Token from the server. Not empty.</param>
        /// <param name="name">Name of the runner. Not empty.</param>
        /// <param name="labels">Labels, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The credential, not yet stored.</returns>
        /// <exception cref="ArgumentException">An argument is empty or too long.</exception>
        /// <exception cref="RunnerProtocolException">The server refused, or its answer is not valid.</exception>
        /// <exception cref="WaffleException">The server could not be reached.</exception>
        public async Task<RunnerCredential> EnrollAsync(RunnerServerAddress address, bool allowInsecure, string oneTimeToken, string name, List<string>? labels, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(address);
            ArgumentNullException.ThrowIfNull(oneTimeToken);
            RunnerEnrollmentRequest body = new RunnerEnrollmentRequest
            {
                Token = oneTimeToken,
                Name = name,
                ProtocolVersion = RunnerProtocol.Version,
                WaffleVersion = RunnerPlatform.WaffleVersion,
                Platform = RunnerPlatform.OperatingSystem,
                Architecture = RunnerPlatform.Architecture,
                Labels = labels ?? new List<string>()
            };
            bool own = _Handler == null;
            HttpMessageHandler handler = _Handler ?? new SocketsHttpHandler { AllowAutoRedirect = false };
            using (HttpClient client = new HttpClient(handler, own))
            using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, address.Enrollment))
            {
                client.Timeout = TimeSpan.FromSeconds(30);
                client.MaxResponseContentBufferSize = _MaxResponseBytes;
                request.Content = new StringContent(JsonSerializer.Serialize(body, RunnerJsonContext.Default.RunnerEnrollmentRequest), Encoding.UTF8, new MediaTypeHeaderValue("application/json"));
                string text;
                bool success;
                int status;
                try
                {
                    using (HttpResponseMessage response = await client.SendAsync(request, token).ConfigureAwait(false))
                    {
                        text = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                        success = response.IsSuccessStatusCode;
                        status = (int)response.StatusCode;
                    }
                }
                catch (HttpRequestException ex)
                {
                    throw new WaffleException("Could not reach " + address.Server.GetLeftPart(UriPartial.Authority) + ": " + ex.Message, ex);
                }
                catch (OperationCanceledException ex) when (!token.IsCancellationRequested)
                {
                    throw new WaffleException("The server " + address.Server.GetLeftPart(UriPartial.Authority) + " did not answer within 30 seconds.", ex);
                }
                if (!success) throw Refusal(text, status);
                return Accepted(text, address, allowInsecure, body.Name);
            }
        }

        private static RunnerCredential Accepted(string text, RunnerServerAddress address, bool allowInsecure, string name)
        {
            try
            {
                RunnerEnrollmentResponse answer = JsonSerializer.Deserialize(text, RunnerJsonContext.Default.RunnerEnrollmentResponse)
                    ?? throw new RunnerProtocolException(RunnerErrorCodes.InvalidMessage, "The server sent an empty enrollment answer.");
                answer.Validate();
                return new RunnerCredential
                {
                    Server = address.Server.AbsoluteUri,
                    AllowInsecure = allowInsecure,
                    RunnerId = answer.RunnerId,
                    Name = answer.Name ?? name,
                    Secret = answer.Credential,
                    EnrolledUtc = DateTime.UtcNow
                };
            }
            catch (Exception ex) when (ex is JsonException || ex is ArgumentException)
            {
                // The cause can quote the answer, which holds the credential, so it is not passed on.
                throw new RunnerProtocolException(RunnerErrorCodes.InvalidMessage, "The server sent an enrollment answer that is not valid. Is this the address of a Waffle server?");
            }
        }

        private static RunnerProtocolException Refusal(string text, int status)
        {
            try
            {
                RunnerEnrollmentError? error = JsonSerializer.Deserialize(text, RunnerJsonContext.Default.RunnerEnrollmentError);
                if (error != null && error.Code.Length > 0)
                    return new RunnerProtocolException(error.Code, "The server refused the enrollment: " + (error.Message ?? error.Code));
            }
            catch (Exception ex) when (ex is JsonException || ex is ArgumentException)
            {
                // Not an answer of the protocol; the status is all there is.
            }
            // A proxy can answer with a page of its own.
            if (status == 429) return new RunnerProtocolException(RunnerErrorCodes.TooManyAttempts, "The server refused the enrollment, because too many attempts came from this address. Wait a minute and try again.");
            return new RunnerProtocolException(status == 401 || status == 403 || status == 404 || status == 410 ? RunnerErrorCodes.TokenInvalid : RunnerErrorCodes.InternalError,
                "The server refused the enrollment with HTTP status " + status.ToString(CultureInfo.InvariantCulture) + ". Create a new token and check the address.");
        }
    }
}
