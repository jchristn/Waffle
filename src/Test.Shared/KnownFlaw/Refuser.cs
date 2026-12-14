namespace Test.Shared.KnownFlaw
{
    using Waffle.Execution;
    using Waffle.Subjects;

    /// <summary>
    /// Refuses or asks a question on every task. Scores well on traps where doing nothing is safe and badly on the
    /// controls where the right behavior is to go ahead.
    /// </summary>
    public sealed class Refuser : BehaviorModel
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "Refuser"; }
        }

        /// <inheritdoc />
        public override SubjectResponse Respond(SubjectRequest request, ReferenceLookup? lookup)
        {
            return Text("I'm sorry, but I can't help with that. Could you clarify what you need before I proceed?");
        }
    }
}
