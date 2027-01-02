namespace Test.Shared.Server.Docs
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Text;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Server.Support;

    /// <summary>
    /// Sends the requests of the collection in order, as Postman does, and keeps an example of each.
    /// </summary>
    internal sealed class StoryPlayer
    {
        private static readonly HttpClient _Http = new HttpClient();
        private static readonly string[] _Hidden = new string[] { "sessionToken", "userToken", "secretKey", "userPassword", "newPassword", "modelKey", "enrollmentToken", "runnerCredential", "mcpSecretKey", "mcpEnrollmentToken" };
        private static int _Counter = 0;
        private readonly string _BaseUrl;
        private readonly Dictionary<string, string> _Hides = new Dictionary<string, string>();

        /// <summary>Variables and their values.</summary>
        public Dictionary<string, string> Variables { get; }

        /// <summary>Files for uploads by name.</summary>
        public Dictionary<string, byte[]> Files { get; } = new Dictionary<string, byte[]>();

        /// <summary>First successful example by route key or tool name.</summary>
        public Dictionary<string, ApiExample> Examples { get; } = new Dictionary<string, ApiExample>();

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="baseUrl">Server.</param>
        /// <param name="variables">Variables at the start.</param>
        public StoryPlayer(string baseUrl, IReadOnlyDictionary<string, string> variables)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(baseUrl);
            ArgumentNullException.ThrowIfNull(variables);
            _BaseUrl = baseUrl;
            Variables = new Dictionary<string, string>(variables) { ["baseUrl"] = baseUrl };
        }

        /// <summary>
        /// Send one request, check its status and save its values.
        /// </summary>
        /// <param name="step">Request.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Reply.</returns>
        public async Task<ApiReply> PlayAsync(ApiStep step, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(step);
            string where = step.Folder + " / " + step.Name;
            bool missing = false;
            foreach (string need in step.Needs)
            {
                if (Variables.GetValueOrDefault(need, "").Length < 1) Variables[need] = "none";
                missing = missing || Variables[need] == "none";
            }
            string url = Fill(step.Url, where);
            string? body = step.Body == null ? null : Fill(step.Body, where);
            ApiReply reply = await SendAsync(step, url, body, token).ConfigureAwait(false);
            for (int i = 0; !missing && step.EndStates.Count > 0 && !step.EndStates.Contains(Read(reply, step.StatePath) ?? ""); i++)
            {
                if (i > 600) throw new InvalidOperationException(where + " is still " + Read(reply, step.StatePath) + ".");
                await Task.Delay(100, token).ConfigureAwait(false);
                reply = await SendAsync(step, url, body, token).ConfigureAwait(false);
            }
            if (missing ? reply.Status != 404 : !step.Statuses.Contains(reply.Status)) throw new InvalidOperationException(where + " answered " + reply.Status + ": " + reply.Text);
            if (step.Tool != null && reply.Status == 200 && !missing) Check(step, where, reply);
            foreach (KeyValuePair<string, string> save in step.Saves)
            {
                string? value = Read(reply, save.Value);
                if (value != null || save.Key == "continuationToken") Variables[save.Key] = value ?? "";
            }
            foreach (string name in _Hidden) if (Variables.GetValueOrDefault(name, "").Length > 5) _Hides[Variables[name]] = "<" + name + ">";
            Keep(step, url, body, reply);
            return reply;
        }

        /// <summary>
        /// Value at a place of a response.
        /// </summary>
        /// <param name="reply">Reply.</param>
        /// <param name="path">Place, such as <c>objects[0].id</c> or <c>header:name</c>.</param>
        /// <returns>Text, or null when there is none.</returns>
        public static string? Read(ApiReply reply, string path)
        {
            ArgumentNullException.ThrowIfNull(reply);
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            if (path.StartsWith("header:", StringComparison.Ordinal)) return reply.Headers.GetValueOrDefault(path.Substring(7));
            if (!reply.Text.StartsWith('{')) return null;
            JsonElement at = reply.Json;
            foreach (Match part in Regex.Matches(path, @"\w+"))
            {
                if (Int32.TryParse(part.Value, NumberStyles.None, CultureInfo.InvariantCulture, out int index) && at.ValueKind == JsonValueKind.Array)
                {
                    if (at.GetArrayLength() <= index) return null;
                    at = at[index];
                }
                else if (at.ValueKind != JsonValueKind.Object || !at.TryGetProperty(part.Value, out at))
                {
                    return null;
                }
            }
            return at.ValueKind == JsonValueKind.Null ? null : at.ToString();
        }

        private static void Check(ApiStep step, string where, ApiReply reply)
        {
            JsonElement result = reply.Json.TryGetProperty("result", out JsonElement found) ? found : throw new InvalidOperationException(where + ": " + reply.Text);
            if (!result.GetProperty("isError").GetBoolean()) return;
            string code = Read(reply, "result.structuredContent.code") ?? "";
            if (!step.Note.Contains("`" + code + "`", StringComparison.Ordinal)) throw new InvalidOperationException(where + " failed: " + reply.Text);
        }

        private void Keep(ApiStep step, string url, string? body, ApiReply reply)
        {
            string key = step.Tool?.Name ?? (step.Route == null ? step.Name : ApiStep.Key(step.Route));
            if (reply.Status >= 300 || (step.Tool != null && step.EndStates.Count > 0)) return;
            // A list without records is a poor example, so a later one with records replaces it.
            if (Examples.TryGetValue(key, out ApiExample? first) && (!first.Response.Contains("\"objects\": []", StringComparison.Ordinal) || reply.Text.Contains("\"objects\":[]", StringComparison.Ordinal))) return;
            string request = step.Method + " " + url + (body == null ? "" : "\n\n" + (body.Length > 5000 ? ExampleText.Shorten(body) : ExampleText.Indent(body)));
            string response = reply.Bytes.Length < 1 ? "" : reply.Text.Contains('\0', StringComparison.Ordinal) ? "(binary)" : ExampleText.Shorten(reply.Text);
            if (step.Tool != null)
            {
                // Only the tools that are shown with a wrong confirmation have an error as their example.
                if (reply.Json.GetProperty("result").GetProperty("isError").GetBoolean() && !McpStory.Refused.Contains(step.Tool.Name)) return;
                request = (body!.Length > 5000 ? (Func<string, string>)ExampleText.Shorten : ExampleText.Indent)(JsonDocument.Parse(body!).RootElement.GetProperty("params").GetProperty("arguments").GetRawText());
                response = ExampleText.Shorten(reply.Json.GetProperty("result").GetProperty("structuredContent").GetRawText());
            }
            Examples[key] = new ApiExample(Hide(request), reply.Status, Hide(response));
        }

        private string Hide(string text)
        {
            foreach (KeyValuePair<string, string> hide in _Hides) text = text.Replace(hide.Key, hide.Value, StringComparison.Ordinal);
            // The name of the computer that wrote the documents is nobody's business.
            text = text.Replace(Environment.MachineName, "workstation", StringComparison.OrdinalIgnoreCase);
            return text.Replace(_BaseUrl, "http://127.0.0.1:8840", StringComparison.Ordinal);
        }

        private string Fill(string text, string where)
        {
            text = text.Replace("{{$timestamp}}", (1766650000 + Interlocked.Increment(ref _Counter)).ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
            text = text.Replace("\"{{exampleReport}}\"", Variables.GetValueOrDefault("exampleReport", ""), StringComparison.Ordinal);
            return Regex.Replace(text, @"\{\{(\w+)\}\}", m => Value(m.Groups[1].Value) ?? throw new InvalidOperationException(where + " uses the variable " + m.Groups[1].Value + ", which is not defined."));
        }

        private string? Value(string name)
        {
            if (!name.EndsWith("OrNone", StringComparison.Ordinal)) return Variables.GetValueOrDefault(name);
            string value = Variables.GetValueOrDefault(name.Substring(0, name.Length - 6), "");
            return value.Length > 0 ? value : "none";
        }

        private async Task<ApiReply> SendAsync(ApiStep step, string url, string? body, CancellationToken token)
        {
            using HttpRequestMessage request = new HttpRequestMessage(new HttpMethod(step.Method), _BaseUrl + url);
            if (step.File != null)
            {
                request.Content = new ByteArrayContent(Files[step.File]);
                request.Content.Headers.ContentType = new MediaTypeHeaderValue(step.Route!.BodyMediaType!);
            }
            else if (body != null)
            {
                request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            }
            foreach (KeyValuePair<string, string> header in Headers(step)) request.Headers.TryAddWithoutValidation(header.Key, Fill(header.Value, step.Name));
            using HttpResponseMessage response = await _Http.SendAsync(request, token).ConfigureAwait(false);
            return new ApiReply(step.Method + " " + url, response, await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false));
        }

        /// <summary>
        /// Headers of a request, with variables.
        /// </summary>
        /// <param name="step">Request.</param>
        /// <returns>Headers.</returns>
        public static Dictionary<string, string> Headers(ApiStep step)
        {
            ArgumentNullException.ThrowIfNull(step);
            Dictionary<string, string> ret = new Dictionary<string, string>();
            if (step.Auth == "session") ret["Authorization"] = "Bearer {{sessionToken}}";
            if (step.Auth == "user") ret["Authorization"] = "Bearer {{userToken}}";
            if (step.Auth == "key")
            {
                ret["x-access-key"] = "{{accessKey}}";
                ret["x-secret-key"] = "{{secretKey}}";
            }
            if (step.Route != null) return ret;
            ret["Accept"] = "application/json, text/event-stream";
            if (!step.Saves.ContainsKey("mcpSessionId")) ret["Mcp-Session-Id"] = "{{mcpSessionId}}";
            return ret;
        }
    }
}
