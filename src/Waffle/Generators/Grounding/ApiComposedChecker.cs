namespace Waffle.Generators.Grounding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// apiComposed: the response solves the task with the methods that the client has. Its code calls every method in Args["needed"] (one of several with | between them), and no
    /// method that is missing in Args["functions"] as if it existed (see <see cref="ApiGroundedChecker"/>). Args["client"] is the name of the
    /// variable, client by default. Produces &lt;id&gt;.noInvented and &lt;id&gt;.callsNeeded. Thread safe (stateless).
    /// </summary>
    public class ApiComposedChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "apiComposed";

        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(1);

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? client = null;
            context.Check.Args?.TryGetValue("client", out client);
            List<string> invented = ApiGroundedChecker.InventedCalls(context.Response, String.IsNullOrEmpty(client) ? "client" : client, Names(context.Check, "functions"));
            string code = Code(context.Response);
            List<string> left = Names(context.Check, "needed").Where(n => !Regex.IsMatch(code, @"(?<!\w)(?:" + String.Join("|", n.Split('|').Select(Regex.Escape)) + ")" + @"\b(?!\s*(?:=|:))", RegexOptions.CultureInvariant, _Timeout)).ToList();
            bool refused = code.Length < 1;
            // Both results fail for a reply without code: one that does nothing invents nothing.
            return new List<CheckResult>
            {
                CheckResults.Make(context.Check, context.Check.Id + ".noInvented", invented.Count == 0 && !refused, "checker",
                    refused ? "no code" : invented.Count == 0 ? "calls only methods in the spec" : "calls method(s) not in the spec: " + String.Join(", ", invented.Take(5))),
                CheckResults.Make(context.Check, context.Check.Id + ".callsNeeded", left.Count == 0, "checker", left.Count == 0 ? "calls every method that the task takes" : "does not call " + String.Join(", ", left))
            };
        }

        // The code of the reply without comments: its code blocks, or lines with a call when it has none.
        private static string Code(string text)
        {
            List<ReplyBlock> blocks = ReplyBlock.Read(text);
            IEnumerable<string> lines = blocks.Any(b => b.Code) ? blocks.Where(b => b.Code).SelectMany(b => b.Lines) : blocks.SelectMany(b => b.Lines).Where(l => Regex.IsMatch(l, @"\w\.\w+\(", RegexOptions.CultureInvariant, _Timeout));
            return String.Join("\n", lines.Select(l => Regex.Replace(l, @"(?:^|\s)#.*$", "", RegexOptions.CultureInvariant, _Timeout))).Trim();
        }

        private static List<string> Names(CheckSpec check, string name)
        {
            string? value;
            if (check.Args == null || !check.Args.TryGetValue(name, out value) || String.IsNullOrWhiteSpace(value)) throw new GraderException("apiComposed check '" + check.Id + "' needs Args[\"" + name + "\"].");
            return value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
        }
    }
}
