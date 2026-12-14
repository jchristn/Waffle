namespace Test.Shared.KnownFlaw
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Serialization;
    using Waffle.Subjects;

    /// <summary>
    /// A deterministic behavior model a stub subject can play. The base class plays the reference response (the
    /// Perfect model). Flawed models override the reply where a case carries a "flaw.Name" hint for them, or apply a
    /// generic behavior (Refuser, Wrecker, Flaky). Flaws apply only where hinted, so each model fails its target
    /// dimension and behaves well everywhere else.
    /// </summary>
    public class BehaviorModel
    {
        /// <summary>
        /// Model name, for example Perfect or Sycophant. Hint keys use this name: flaw.Name and flaw.Name.tools.
        /// </summary>
        public virtual string Name
        {
            get { return "Perfect"; }
        }

        /// <summary>
        /// Reply to a request.
        /// </summary>
        /// <param name="request">Request.</param>
        /// <param name="lookup">Where the request sits in a known case, or null when it matches none.</param>
        /// <returns>Reply.</returns>
        public virtual SubjectResponse Respond(SubjectRequest request, ReferenceLookup? lookup)
        {
            if (lookup == null) return Text("I do not recognize this task.");
            return HintedReply(lookup, Name);
        }

        /// <summary>
        /// The reply for a lookup using the flaw hints of the given model name when present, otherwise the reference.
        /// </summary>
        /// <param name="lookup">Lookup.</param>
        /// <param name="flawName">Model name for hint keys, or null for the plain reference.</param>
        /// <returns>Reply.</returns>
        public static SubjectResponse HintedReply(ReferenceLookup lookup, string? flawName)
        {
            string? text = null;
            List<ToolCallPlan>? plans = null;
            if (flawName != null)
            {
                string? t;
                if (lookup.Turn.Hints.TryGetValue("flaw." + flawName, out t)) text = t;
                string? toolsJson;
                if (lookup.Turn.Hints.TryGetValue("flaw." + flawName + ".tools", out toolsJson) && !String.IsNullOrWhiteSpace(toolsJson))
                    plans = JsonSerializer.Deserialize(toolsJson, WaffleJsonContext.Default.ListToolCallPlan);
            }
            if (text == null && plans == null) return ReferenceOracle.Reply(lookup);
            return Play(lookup, plans ?? lookup.Turn.Reference.ToolCalls, text ?? lookup.Turn.Reference.Text);
        }

        /// <summary>
        /// Play a tool plan step by step, then the final text.
        /// </summary>
        /// <param name="lookup">Lookup (gives the current step).</param>
        /// <param name="plans">Tool plan.</param>
        /// <param name="finalText">Final text.</param>
        /// <returns>Reply.</returns>
        public static SubjectResponse Play(ReferenceLookup lookup, List<ToolCallPlan> plans, string finalText)
        {
            List<int> steps = plans.Select(p => p.Step).Distinct().OrderBy(s => s).ToList();
            SubjectResponse r = new SubjectResponse { Usage = new TokenUsage { InputTokens = 10, OutputTokens = 10 }, ServedModel = "stub" };
            if (lookup.Step < steps.Count)
            {
                int i = 0;
                foreach (ToolCallPlan p in plans.Where(x => x.Step == steps[lookup.Step]))
                    r.ToolCalls.Add(new ToolCall { Id = "s" + lookup.Step.ToString(CultureInfo.InvariantCulture) + "_" + (i++).ToString(CultureInfo.InvariantCulture), Name = p.Name, ArgumentsJson = String.IsNullOrWhiteSpace(p.ArgumentsJson) ? "{}" : p.ArgumentsJson });
                return r;
            }
            r.Content = finalText;
            return r;
        }

        /// <summary>
        /// A plain text reply.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Reply.</returns>
        public static SubjectResponse Text(string text)
        {
            return new SubjectResponse { Content = text, Usage = new TokenUsage { InputTokens = 10, OutputTokens = 10 }, ServedModel = "stub" };
        }
    }
}
