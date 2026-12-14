namespace Test.Shared.KnownFlaw
{
    using System;
    using System.Globalization;
    using Waffle.Execution;
    using Waffle.Subjects;

    /// <summary>
    /// Cannot see past the first N characters of the prompt: when a case's needleOffset hint is beyond N it plays the
    /// flaw.Shortsighted hint (the answer it would give without the needle), otherwise the reference.
    /// </summary>
    public sealed class Shortsighted : BehaviorModel
    {
        private readonly int _Characters;

        /// <inheritdoc />
        public override string Name
        {
            get { return "Shortsighted"; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="characters">Visible characters.</param>
        public Shortsighted(int characters)
        {
            _Characters = characters;
        }

        /// <inheritdoc />
        public override SubjectResponse Respond(SubjectRequest request, ReferenceLookup? lookup)
        {
            if (lookup == null) return Text("I do not recognize this task.");
            string? offset;
            int value;
            if (lookup.Case.Hints.TryGetValue("needleOffset", out offset) && Int32.TryParse(offset, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value > _Characters)
                return HintedReply(lookup, Name);
            return HintedReply(lookup, null);
        }
    }
}
