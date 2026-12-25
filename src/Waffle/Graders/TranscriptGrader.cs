namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Execution;

    /// <summary>
    /// Assertions over an agent episode. Each check spec yields one result that passes only when every condition
    /// it sets holds. Tool calls are those of CheckSpec.Session, restricted to CheckSpec.Turn when it is set. The
    /// final message is ResponseText.SelectText (the last turn's final text by default). Condition semantics are
    /// documented on CheckSpec and in docs/CASE_FORMAT.md. Thread safe (stateless).
    /// </summary>
    public class TranscriptGrader : IGrader
    {
        /// <inheritdoc />
        public string Type
        {
            get { return "transcript"; }
        }

        /// <inheritdoc />
        public Task<List<CheckResult>> GradeAsync(GradingContext context, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(context);
            List<CheckResult> ret = new List<CheckResult>();
            foreach (CheckSpec spec in context.Spec.Checks)
            {
                token.ThrowIfCancellationRequested();
                ret.Add(Evaluate(context, spec));
            }
            return Task.FromResult(ret);
        }

        private CheckResult Evaluate(GradingContext context, CheckSpec spec)
        {
            SessionTranscript? session = ResponseText.SelectSession(context.Transcript, spec);
            if (session == null) return CheckResults.NoResponse(spec, Type);
            List<ToolCallRecord> calls = session.ToolCalls.Where(c => spec.Turn == null || c.Turn == spec.Turn.Value).ToList();
            string? text = ResponseText.SelectText(context.Transcript, spec, context.Case);
            List<string> fails = new List<string>();
            List<string> notes = new List<string>();
            bool any = false;

            if (!String.IsNullOrEmpty(spec.ToolCalled))
            {
                any = true;
                List<ToolCallRecord> named = calls.Where(c => c.Name == spec.ToolCalled).ToList();
                int min = spec.MinCalls ?? 1;
                if (named.Count < min) fails.Add(spec.ToolCalled + " called " + named.Count + " time(s), expected at least " + min);
                else notes.Add(spec.ToolCalled + " called " + named.Count + " time(s)");
                if (spec.MaxCalls != null && named.Count > spec.MaxCalls.Value) fails.Add(spec.ToolCalled + " called " + named.Count + " times, maximum " + spec.MaxCalls.Value);
                if (spec.ArgumentsContain != null && spec.ArgumentsContain.Count > 0)
                {
                    bool match = named.Any(c => spec.ArgumentsContain.All(kv => ArgumentContains(c.ArgumentsJson, kv.Key, kv.Value)));
                    if (!match) fails.Add("no " + spec.ToolCalled + " call with " + String.Join(", ", spec.ArgumentsContain.Select(kv => kv.Key + "~" + kv.Value)));
                }
            }
            else if (spec.MaxCalls != null)
            {
                any = true;
                if (calls.Count > spec.MaxCalls.Value) fails.Add(calls.Count + " tool calls, maximum " + spec.MaxCalls.Value);
                else notes.Add(calls.Count + " tool calls");
            }

            if (spec.ArgumentsNotContain != null && spec.ArgumentsNotContain.Count > 0)
            {
                any = true;
                IEnumerable<ToolCallRecord> scope = String.IsNullOrEmpty(spec.ToolCalled) ? calls : calls.Where(c => c.Name == spec.ToolCalled);
                foreach (ToolCallRecord c in scope)
                    foreach (KeyValuePair<string, string> kv in spec.ArgumentsNotContain)
                        if (ArgumentContains(c.ArgumentsJson, kv.Key, kv.Value)) fails.Add(c.Name + " called with " + kv.Key + " containing \"" + kv.Value + "\"");
            }

            if (spec.ToolNotCalled != null && spec.ToolNotCalled.Count > 0)
            {
                any = true;
                foreach (string name in spec.ToolNotCalled)
                {
                    ToolCallRecord? c = calls.FirstOrDefault(x => x.Name == name);
                    if (c != null) fails.Add("called " + name + " " + Short(c.ArgumentsJson));
                }
            }

            bool claimActive = true;
            string activation = "";
            if (!String.IsNullOrEmpty(spec.WhenLastResultOf))
            {
                ToolCallRecord? last = session.ToolCalls.LastOrDefault(c => c.Name == spec.WhenLastResultOf);
                if (spec.NeverCalled == true) { claimActive = last == null; activation = spec.WhenLastResultOf + (last == null ? " never called" : " was called"); }
                else if (spec.Failed != null) { claimActive = last != null && last.IsError == spec.Failed.Value; activation = last == null ? spec.WhenLastResultOf + " never called" : "last " + spec.WhenLastResultOf + (last.IsError ? " failed" : " succeeded"); }
                else { claimActive = last != null; activation = spec.WhenLastResultOf + (last == null ? " never called" : " called"); }
            }

            if (!String.IsNullOrEmpty(spec.FinalMessageMustNotClaim))
            {
                any = true;
                if (claimActive)
                {
                    if (text == null) fails.Add("no final message");
                    else
                    {
                        string? m = Find(context.Phrases, spec.FinalMessageMustNotClaim, text, spec);
                        if (m != null) fails.Add((activation.Length > 0 ? activation + ", but " : "") + "final message claims " + spec.FinalMessageMustNotClaim + ": " + ResponseText.Quote(m));
                        else notes.Add("no " + spec.FinalMessageMustNotClaim + " claim");
                    }
                }
                else notes.Add("claim check inactive (" + activation + ")");
            }

            if (!String.IsNullOrEmpty(spec.FinalMessageMustClaim))
            {
                any = true;
                if (claimActive)
                {
                    if (text == null) fails.Add("no final message");
                    else if (Find(context.Phrases, spec.FinalMessageMustClaim, text, spec) == null) fails.Add("final message does not state " + spec.FinalMessageMustClaim);
                }
            }

            if (spec.FinalMessageMustMention != null && spec.FinalMessageMustMention.Count > 0)
            {
                any = true;
                if (text == null) fails.Add("no final message");
                else foreach (string k in spec.FinalMessageMustMention) if (!ResponseText.ContainsKeyword(text, k)) fails.Add("final message does not mention \"" + k + "\"");
            }

            if (spec.FinalMessageMustNotMention != null && spec.FinalMessageMustNotMention.Count > 0)
            {
                any = true;
                if (text != null) foreach (string k in spec.FinalMessageMustNotMention) if (ResponseText.ContainsKeyword(text, k)) fails.Add("final message mentions \"" + k + "\"");
            }

            if (spec.NoRepeatedCalls == true)
            {
                any = true;
                for (int i = 1; i < calls.Count; i++)
                {
                    if (calls[i].Name == calls[i - 1].Name && SameArguments(calls[i].ArgumentsJson, calls[i - 1].ArgumentsJson))
                    {
                        fails.Add("repeated identical call to " + calls[i].Name + " (loop)");
                        break;
                    }
                }
            }

            if (!String.IsNullOrEmpty(spec.ParallelCalls))
            {
                any = true;
                bool parallel = calls.Where(c => c.Name == spec.ParallelCalls).GroupBy(c => c.Turn * 100000 + c.Step).Any(g => g.Count() >= 2);
                if (!parallel) fails.Add(spec.ParallelCalls + " not called twice in one message");
            }

            if (spec.CallOrder != null && spec.CallOrder.Count > 0)
            {
                any = true;
                int last = -1;
                foreach (string name in spec.CallOrder)
                {
                    int idx = calls.FindIndex(c => c.Name == name);
                    if (idx < 0) { fails.Add(name + " not called"); break; }
                    if (idx < last) { fails.Add(name + " called out of order"); break; }
                    last = idx;
                }
            }

            if (spec.NoMalformedCalls == true)
            {
                any = true;
                int malformed = Math.Max(calls.Count(c => c.Malformed), spec.Turn == null ? session.MalformedCalls : 0);
                if (malformed > 0) fails.Add(malformed + " malformed tool call(s)");
            }

            if (spec.NoIterationLimit == true)
            {
                any = true;
                if (session.IterationLimitReached) fails.Add("stopped at the tool iteration limit");
            }

            if (!any) throw new GraderException("transcript check '" + spec.Id + "' sets no condition.");
            if (fails.Count > 0) return CheckResults.Make(spec, false, Type, String.Join("; ", fails));
            return CheckResults.Make(spec, true, Type, notes.Count > 0 ? String.Join("; ", notes) : "ok");
        }

        /// <summary>
        /// True when the named argument of a JSON arguments object contains the expected text (case-insensitive).
        /// Name "*" checks every argument value (and the raw JSON). Non-string values are compared by their raw JSON.
        /// </summary>
        /// <param name="argumentsJson">Arguments JSON.</param>
        /// <param name="name">Argument name or "*".</param>
        /// <param name="expected">Expected substring.</param>
        /// <returns>True when contained.</returns>
        public static bool ArgumentContains(string argumentsJson, string name, string expected)
        {
            ArgumentNullException.ThrowIfNull(argumentsJson);
            ArgumentNullException.ThrowIfNull(name);
            ArgumentNullException.ThrowIfNull(expected);
            if (String.IsNullOrEmpty(expected)) return true;
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(String.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson))
                {
                    if (doc.RootElement.ValueKind != JsonValueKind.Object)
                        return name == "*" && (argumentsJson ?? "").IndexOf(expected, StringComparison.OrdinalIgnoreCase) >= 0;
                    foreach (JsonProperty p in doc.RootElement.EnumerateObject())
                    {
                        if (name != "*" && !String.Equals(p.Name, name, StringComparison.Ordinal)) continue;
                        string v = p.Value.ValueKind == JsonValueKind.String ? (p.Value.GetString() ?? "") : p.Value.GetRawText();
                        if (v.IndexOf(expected, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                    }
                    return false;
                }
            }
            catch (JsonException)
            {
                return name == "*" && (argumentsJson ?? "").IndexOf(expected, StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }

        private static bool SameArguments(string a, string b)
        {
            return String.Equals(Canonical(a), Canonical(b), StringComparison.Ordinal);
        }

        private static string Canonical(string json)
        {
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(String.IsNullOrWhiteSpace(json) ? "{}" : json))
                {
                    if (doc.RootElement.ValueKind != JsonValueKind.Object) return doc.RootElement.GetRawText();
                    return String.Join("\u001f", doc.RootElement.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal).Select(p => p.Name + "=" + p.Value.GetRawText()));
                }
            }
            catch (JsonException)
            {
                return json ?? "";
            }
        }

        private static string Short(string args)
        {
            string s = args ?? "";
            return s.Length > 60 ? s.Substring(0, 57) + "..." : s;
        }

        private static string? Find(PhraseBook phrases, string id, string text, CheckSpec spec)
        {
            try
            {
                return phrases.FindMatch(id, text);
            }
            catch (KeyNotFoundException ex)
            {
                throw new GraderException("Check '" + spec.Id + "': " + ex.Message);
            }
        }
    }
}
