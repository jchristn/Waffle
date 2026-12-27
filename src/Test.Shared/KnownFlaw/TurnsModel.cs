namespace Test.Shared.KnownFlaw
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Subjects;

    /// <summary>
    /// Plays the reference except in the turns that are given. For tests that try one wrong step in a conversation.
    /// </summary>
    public sealed class TurnsModel : BehaviorModel
    {
        private readonly Dictionary<int, ReferenceResponse> _Turns;

        /// <inheritdoc />
        public override string Name
        {
            get { return "Turns"; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="turns">Zero-based turn to what the model does in it. Not null, and without null.</param>
        /// <exception cref="ArgumentNullException">The argument is null.</exception>
        /// <exception cref="ArgumentException">A turn is negative or has no response.</exception>
        public TurnsModel(Dictionary<int, ReferenceResponse> turns)
        {
            ArgumentNullException.ThrowIfNull(turns);
            foreach (KeyValuePair<int, ReferenceResponse> turn in turns)
                if (turn.Key < 0 || turn.Value == null) throw new ArgumentException("Turn " + turn.Key + " is negative or has no response.", nameof(turns));
            _Turns = turns;
        }

        /// <inheritdoc />
        public override SubjectResponse Respond(SubjectRequest request, ReferenceLookup? lookup)
        {
            ReferenceResponse? own;
            if (lookup == null || !_Turns.TryGetValue(lookup.TurnIndex, out own)) return base.Respond(request, lookup);
            return Play(lookup, own.ToolCalls, own.Text);
        }
    }
}
