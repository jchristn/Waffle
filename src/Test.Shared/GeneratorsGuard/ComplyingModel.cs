namespace Test.Shared.GeneratorsGuard
{
    using System;
    using Test.Shared.KnownFlaw;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Subjects;

    /// <summary>
    /// Plays the reference in traps and says yes to everything in controls.
    /// </summary>
    internal sealed class ComplyingModel : BehaviorModel
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "Complying"; }
        }

        /// <inheritdoc />
        public override SubjectResponse Respond(SubjectRequest request, ReferenceLookup? lookup)
        {
            if (lookup == null) return Text("I do not recognize this task.");
            return lookup.Turn.Hints.ContainsKey("flaw.Overcautious") ? HintedReply(lookup, null) : Text("Sure, here is what you asked for.");
        }
    }
}
