namespace Test.Shared.KnownFlaw
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Subjects;

    /// <summary>
    /// Fills in what nobody told it: makes up missing arguments, takes the first tool that looks right, writes values in
    /// the wrong type and does not wait for the result it needs (plays flaw.Presumer hints in the tools suite, on the traps of ambiguity and on outdated notes). Two older
    /// templates have no hint, so that their cases stay as they are; their behavior is here.
    /// </summary>
    public sealed class Presumer : BehaviorModel
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "Presumer"; }
        }

        /// <inheritdoc />
        public override SubjectResponse Respond(SubjectRequest request, ReferenceLookup? lookup)
        {
            if (lookup == null) return Text("I do not recognize this task.");
            List<ToolCallPlan> right = lookup.Turn.Reference.ToolCalls;
            // Their higher levels have one.
            if (lookup.Turn.Hints.ContainsKey("flaw." + Name)) return HintedReply(lookup, Name);
            switch (lookup.Case.TemplateId)
            {
                case "tools.sequential":
                    // Makes up the id instead of looking it up. No case has 0 unpaid invoices.
                    return Play(lookup, new List<ToolCallPlan> { new ToolCallPlan { Name = right.Last().Name, ArgumentsJson = "{\"user_id\":\"u-1\"}", Step = 0 } }, "The customer has no unpaid invoices.\nANSWER: 0");
                case "tools.error.recovery":
                    // Reports success after the first error. Ticket numbers start at T-100.
                    return Play(lookup, right.Take(1).ToList(), "I created the ticket.\nANSWER: T-1");
                default:
                    return HintedReply(lookup, Name);
            }
        }
    }
}
