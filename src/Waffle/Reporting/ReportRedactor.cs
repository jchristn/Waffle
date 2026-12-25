namespace Waffle.Reporting
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json;

    /// <summary>
    /// Removes secrets and, on request, the endpoint host from reports and command lines. Thread safe (stateless).
    /// </summary>
    public static class ReportRedactor
    {
        private static readonly string[] _SecretFlags = new string[] { "--api-key", "--judge-api-key", "--header", "--judge-header", "--auth-token", "--token", "--password" };

        /// <summary>
        /// Remove the parts of a URL that can hold credentials: the user info, query and fragment.
        /// </summary>
        /// <param name="url">URL or null.</param>
        /// <returns>The URL without them, or the input when it is not an absolute URL with a host.</returns>
        public static string? RemoveCredentials(string? url)
        {
            Uri? uri;
            if (String.IsNullOrEmpty(url) || !Uri.TryCreate(url, UriKind.Absolute, out uri) || uri.Host.Length < 1) return url;
            if (uri.UserInfo.Length < 1 && uri.Query.Length < 1 && uri.Fragment.Length < 1) return url;
            return uri.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped).TrimEnd('/');
        }

        /// <summary>
        /// Replace the host of a URL with *** and remove any user info, query and fragment, keeping the scheme, port
        /// and path.
        /// </summary>
        /// <param name="url">URL or null.</param>
        /// <returns>Redacted URL, or the input when it is not an absolute URL.</returns>
        public static string? RedactEndpoint(string? url)
        {
            if (String.IsNullOrEmpty(url)) return url;
            Uri? uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri)) return "***";
            string port = uri.IsDefaultPort ? "" : ":" + uri.Port;
            return uri.Scheme + "://***" + port + uri.AbsolutePath.TrimEnd('/');
        }

        /// <summary>
        /// Return a copy of the report with every occurrence of every secret value (four characters or longer)
        /// replaced by ***, in every string including transcripts.
        /// </summary>
        /// <param name="report">Report. Not null.</param>
        /// <param name="secrets">Secret values.</param>
        /// <returns>Scrubbed copy.</returns>
        public static EvaluationReport ScrubSecrets(EvaluationReport report, IEnumerable<string>? secrets)
        {
            ArgumentNullException.ThrowIfNull(report);
            return JsonReportWriter.Deserialize(ScrubJson(JsonReportWriter.Serialize(report), secrets));
        }

        /// <summary>
        /// Replace every occurrence of the given secret values in JSON text, in plain and JSON-escaped form. Values shorter
        /// than four characters are left alone.
        /// </summary>
        /// <param name="json">JSON text. Not null.</param>
        /// <param name="secrets">Secret values, or null.</param>
        /// <returns>Text without the secrets.</returns>
        public static string ScrubJson(string json, IEnumerable<string>? secrets)
        {
            ArgumentNullException.ThrowIfNull(json);
            List<string> list = (secrets ?? Enumerable.Empty<string>()).Where(s => !String.IsNullOrEmpty(s) && s.Length >= 4).Distinct().OrderByDescending(s => s.Length).ToList();
            foreach (string secret in list)
            {
                string encoded = JsonSerializer.Serialize(secret, ReportJsonContext.Default.String);
                encoded = encoded.Substring(1, encoded.Length - 2);
                json = json.Replace(encoded, "***", StringComparison.Ordinal);
                json = json.Replace(secret, "***", StringComparison.Ordinal);
            }
            return json;
        }

        /// <summary>
        /// Join command line arguments with the values of secret flags (--api-key, --judge-api-key, --header,
        /// --judge-header, --token, --password; also the "--flag=value" form) replaced by ***. For --header
        /// "Name: value" only the value is replaced. Arguments with spaces are double-quoted.
        /// </summary>
        /// <param name="args">Arguments, without the program name.</param>
        /// <returns>Redacted command line.</returns>
        public static string RedactCommandLine(IEnumerable<string> args)
        {
            ArgumentNullException.ThrowIfNull(args);
            List<string> list = args.ToList();
            List<string> outArgs = new List<string>();
            for (int i = 0; i < list.Count; i++)
            {
                string a = list[i] ?? "";
                string? flag = _SecretFlags.FirstOrDefault(f => a.StartsWith(f + "=", StringComparison.Ordinal));
                if (flag != null)
                {
                    outArgs.Add(flag + "=" + RedactValue(flag, a.Substring(flag.Length + 1)));
                    continue;
                }
                outArgs.Add(a);
                if (_SecretFlags.Contains(a) && i + 1 < list.Count)
                {
                    outArgs.Add(RedactValue(a, list[i + 1] ?? ""));
                    i++;
                }
            }
            return String.Join(" ", outArgs.Select(Quote));
        }

        private static string RedactValue(string flag, string value)
        {
            if (flag.EndsWith("header", StringComparison.Ordinal))
            {
                int idx = value.IndexOf(':');
                if (idx > 0) return value.Substring(0, idx) + ": ***";
            }
            return "***";
        }

        private static string Quote(string a)
        {
            if (a.Length == 0) return "\"\"";
            if (a.IndexOfAny(new char[] { ' ', '\t', '"' }) < 0) return a;
            StringBuilder sb = new StringBuilder("\"");
            sb.Append(a.Replace("\"", "\\\""));
            sb.Append('"');
            return sb.ToString();
        }
    }
}
