namespace Waffle.Server.Core.Security
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Removes secrets from headers, URLs and JSON bodies before they are stored.
    /// </summary>
    public static class Redactor
    {
        /// <summary>
        /// Text that replaces a secret.
        /// </summary>
        public const string Mask = "[redacted]";

        private static readonly Regex _Name = new Regex("authorization|password|passwd|secret|token|api[-_]?key|access[-_]?key|cookie|credential|private[-_]?key|master[-_]?key", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private static readonly string[] _Harmless = new string[]
        {
            "continuationToken", "inputTokens", "outputTokens", "maxTokens", "secretId", "credentialId", "keyReference", "tokensEstimated", "tokensSource",
            "cachedInputTokens", "cacheWriteTokens", "reasoningTokens", "estimatedInputTokens", "estimatedOutputTokens", "accessKey", "secretLast4", "secret", "secrets"
        };
        private static readonly Regex _Bearer = new Regex(@"(wfs_|wfe_|wfr_|secret_)[0-9a-f]{16,}|\b(sk|pk|rk)-[A-Za-z0-9_\-]{12,}", RegexOptions.CultureInvariant | RegexOptions.Compiled);

        /// <summary>
        /// Whether a header, query value or JSON field with this name holds a secret.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <returns>True for a secret.</returns>
        public static bool IsSecret(string name)
        {
            Require.NotNull(name, nameof(name));
            return _Name.IsMatch(name);
        }

        /// <summary>
        /// Redact headers.
        /// </summary>
        /// <param name="headers">Headers.</param>
        /// <returns>New map with secret values masked.</returns>
        public static Dictionary<string, string> Headers(IEnumerable<KeyValuePair<string, string>> headers)
        {
            Require.NotNull(headers, nameof(headers));
            Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> header in headers) ret[header.Key] = IsSecret(header.Key) ? Mask : Text(header.Value);
            return ret;
        }

        /// <summary>
        /// Mask secret query values.
        /// </summary>
        /// <param name="url">Path and query.</param>
        /// <returns>Path and query without secrets.</returns>
        public static string Url(string url)
        {
            Require.NotNull(url, nameof(url));
            int at = url.IndexOf('?', StringComparison.Ordinal);
            if (at < 0) return Text(url);
            IEnumerable<string> parts = url.Substring(at + 1).Split('&').Select(p =>
            {
                string name = p.Split('=')[0];
                return p.Contains('=', StringComparison.Ordinal) && IsSecret(Uri.UnescapeDataString(name)) && !_Harmless.Contains(name, StringComparer.Ordinal) ? name + "=" + Mask : p;
            });
            return Text(url.Substring(0, at) + "?" + String.Join("&", parts));
        }

        /// <summary>
        /// Mask secrets in a JSON body. A body that is not JSON is replaced as a whole, because a secret in it could not be
        /// found.
        /// </summary>
        /// <param name="body">Whole body.</param>
        /// <returns>Redacted body.</returns>
        public static string Body(string body)
        {
            Require.NotNull(body, nameof(body));
            if (body.Length < 1) return body;
            try
            {
                JsonNode? node = JsonNode.Parse(body);
                Walk(node);
                return Text(node?.ToJsonString(ServerJson.Options) ?? "null");
            }
            catch (JsonException)
            {
                return "[not JSON]";
            }
        }

        /// <summary>
        /// Mask text that looks like a token or key of this server or a model provider.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Redacted text.</returns>
        public static string Text(string text)
        {
            Require.NotNull(text, nameof(text));
            return _Bearer.Replace(text, Mask);
        }

        private static void Walk(JsonNode? node)
        {
            if (node is JsonArray list)
            {
                foreach (JsonNode? item in list) Walk(item);
            }
            else if (node is JsonObject map)
            {
                foreach (string name in map.Select(p => p.Key).ToList())
                {
                    JsonNode? value = map[name];
                    if (value is JsonValue && IsSecret(name) && !(_Harmless.Contains(name, StringComparer.Ordinal) && !IsText(value, name))) map[name] = Mask;
                    // The value of a stored secret, and settings that hold keys.
                    else if (value is JsonValue && name == "value" && map.Count <= 4 && map.ContainsKey("name")) map[name] = Mask;
                    else Walk(value);
                }
            }
        }

        private static bool IsText(JsonNode value, string name)
        {
            // `secret` is a flag in a setting, but text under the same name would be a secret.
            return (name == "secret" || name == "secrets") && value.GetValueKind() == JsonValueKind.String;
        }
    }
}
