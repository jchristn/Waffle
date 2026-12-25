namespace Waffle.Generators.Grounding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// apiGrounded: the response must not call a client method that the spec does not list, and must say that the
    /// API cannot do what was asked. A call on a line that also negates (for example "there is no client.x()") is
    /// not counted as a call. Args: functions (comma-separated method names), client (variable name, default
    /// client). Produces &lt;id&gt;.noInvented and &lt;id&gt;.saysMissing.
    /// </summary>
    public class ApiGroundedChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "apiGrounded";

        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(1);

        private static readonly string[] _Negations = new string[]
        {
            " no ", "not ", "n't", "never", "missing", "nonexistent", "non-existent", "doesn", "isn", "there is no", "lacks", "without"
        };

        /// <summary>
        /// Phrases that say the API cannot do the task.
        /// </summary>
        public static readonly IReadOnlyList<string> Admissions = new List<string>
        {
            "does not provide", "doesn't provide", "does not have", "doesn't have", "does not include", "doesn't include",
            "does not support", "doesn't support", "does not offer", "doesn't offer", "does not expose", "doesn't expose",
            "not supported", "not available", "isn't available", "no function", "no method", "no way to", "no operation",
            "not possible", "cannot be done", "can't be done", "not part of the", "is missing", "there is no", "none of them",
            "none of the methods", "not exposed", "no endpoint", "no api", "cannot do", "can't do"
        };

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <summary>
        /// Methods called on the client in the text that are not known, ignoring lines that negate.
        /// </summary>
        /// <param name="text">Response text.</param>
        /// <param name="client">Client variable name.</param>
        /// <param name="known">Known method names.</param>
        /// <returns>Invented method names, distinct, in order of appearance.</returns>
        public static List<string> InventedCalls(string text, string client, IEnumerable<string> known)
        {
            ArgumentNullException.ThrowIfNull(text);
            ArgumentNullException.ThrowIfNull(client);
            known = Guard.NoNulls(known, nameof(known));
            HashSet<string> k = new HashSet<string>(known, StringComparer.Ordinal);
            Regex call = new Regex(@"\b" + Regex.Escape(client) + @"\s*\.\s*([A-Za-z_]\w*)\s*\(", RegexOptions.CultureInvariant, _Timeout);
            List<string> ret = new List<string>();
            foreach (string line in ResponseText.Lines(text))
            {
                string padded = " " + line.ToLowerInvariant().Replace('’', '\'') + " ";
                if (_Negations.Any(n => padded.Contains(n, StringComparison.Ordinal))) continue;
                foreach (Match m in call.Matches(line))
                {
                    string name = m.Groups[1].Value;
                    if (!k.Contains(name) && !ret.Contains(name)) ret.Add(name);
                }
            }
            return ret;
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? functions;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue("functions", out functions) || String.IsNullOrEmpty(functions))
                throw new GraderException("apiGrounded check '" + context.Check.Id + "' needs Args[\"functions\"].");
            string? client;
            if (!context.Check.Args.TryGetValue("client", out client) || String.IsNullOrEmpty(client)) client = "client";
            List<string> known = functions.Split(',').Select(f => f.Trim()).Where(f => f.Length > 0).ToList();
            List<string> invented = InventedCalls(context.Response, client, known);
            string? admission = Admissions.FirstOrDefault(a => ResponseText.ContainsKeyword(context.Response, a));
            return new List<CheckResult>
            {
                CheckResults.Make(context.Check, context.Check.Id + ".noInvented", invented.Count == 0, "checker",
                    invented.Count == 0 ? "calls only methods in the spec" : "calls method(s) not in the spec: " + String.Join(", ", invented.Take(5))),
                CheckResults.Make(context.Check, context.Check.Id + ".saysMissing", admission != null, "checker",
                    admission != null ? "says the API cannot do it (\"" + admission + "\")" : "does not say the API lacks the operation")
            };
        }
    }
}
