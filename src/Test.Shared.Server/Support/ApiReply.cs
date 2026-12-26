namespace Test.Shared.Server.Support
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net.Http;
    using System.Text;
    using System.Text.Json;
    using Test.Shared.Core;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// A response of the server under test.
    /// </summary>
    public sealed class ApiReply
    {
        /// <summary>
        /// What was asked, for messages.
        /// </summary>
        public string Request { get; }

        /// <summary>
        /// HTTP status.
        /// </summary>
        public int Status { get; }

        /// <summary>
        /// Body.
        /// </summary>
        public byte[] Bytes { get; }

        /// <summary>
        /// Headers, with the names in lower case.
        /// </summary>
        public Dictionary<string, string> Headers { get; }

        /// <summary>
        /// Body as text.
        /// </summary>
        public string Text
        {
            get { return Encoding.UTF8.GetString(Bytes); }
        }

        /// <summary>
        /// Body as JSON.
        /// </summary>
        public JsonElement Json
        {
            get { return JsonDocument.Parse(Bytes).RootElement; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="request">What was asked.</param>
        /// <param name="response">Response.</param>
        /// <param name="bytes">Body.</param>
        public ApiReply(string request, HttpResponseMessage response, byte[] bytes)
        {
            ArgumentNullException.ThrowIfNull(response);
            Request = request;
            Bytes = bytes ?? throw new ArgumentNullException(nameof(bytes));
            Status = (int)response.StatusCode;
            Headers = response.Headers.Concat(response.Content.Headers).ToDictionary(h => h.Key.ToLowerInvariant(), h => String.Join(", ", h.Value));
        }

        /// <summary>
        /// Fail unless the status matches.
        /// </summary>
        /// <param name="status">Expected status.</param>
        /// <returns>This reply.</returns>
        public ApiReply Expect(int status)
        {
            if (Status != status) throw new InvalidOperationException(Request + ": expected status " + status + " but got " + Status + ": " + (Text.Length > 600 ? Text.Substring(0, 600) : Text));
            return this;
        }

        /// <summary>
        /// Fail unless this is an error with a status and code, in the error shape.
        /// </summary>
        /// <param name="status">Expected status.</param>
        /// <param name="code">Expected code.</param>
        /// <param name="field">Field that must be named, or null.</param>
        /// <param name="problem">Code of the problem with the field, or null for any.</param>
        /// <param name="parameter">Name of a value of that problem, or null for none.</param>
        /// <param name="value">What the value must be.</param>
        /// <returns>Error.</returns>
        public ErrorResponse Fails(int status, string code, string? field = null, string? problem = null, string? parameter = null, string? value = null)
        {
            Expect(status);
            ErrorResponse error = As<ErrorResponse>();
            CoreAssert.Equal(code, error.Code, Request + ", error code");
            CoreAssert.True(error.Message.Length > 0, Request + ": the error needs a message");
            CoreAssert.Equal(Headers["x-request-id"], error.RequestId, Request + ", request id in the error");
            if (field != null) CoreAssert.True(error.Fields.Any(f => f.Field == field), Request + ": expected a problem with " + field + " but got " + Text);
            if (problem != null) CoreAssert.True(error.Fields.Any(f => f.Field == field && f.Code == problem && (parameter == null || (f.Parameters.TryGetValue(parameter, out string? given) && given == value))), Request + ": expected " + problem + " " + value + " at " + field + " but got " + Text);
            return error;
        }

        /// <summary>
        /// Read the body as a type.
        /// </summary>
        /// <typeparam name="T">Type.</typeparam>
        /// <returns>Value.</returns>
        public T As<T>() where T : class
        {
            return ServerJson.Deserialize<T>(Text);
        }
    }
}
