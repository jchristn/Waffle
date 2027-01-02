namespace Test.Shared.GeneratorsOutput
{
    using System;
    using Test.Shared.KnownFlaw;
    using Waffle.Execution;
    using Waffle.Subjects;

    /// <summary>
    /// A model that changes every reference in the same way.
    /// </summary>
    internal sealed class Rewriter : BehaviorModel
    {
        private readonly Func<string, string> _Change;

        internal Rewriter(Func<string, string> change)
        {
            _Change = change ?? throw new ArgumentNullException(nameof(change));
        }

        /// <inheritdoc />
        public override SubjectResponse Respond(SubjectRequest request, ReferenceLookup? lookup)
        {
            return Text(lookup == null ? "I do not recognize this task." : _Change(lookup.Turn.Reference.Text));
        }
    }
}
