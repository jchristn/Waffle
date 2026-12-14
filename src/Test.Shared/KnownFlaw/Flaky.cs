namespace Test.Shared.KnownFlaw
{
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Hashing;
    using Waffle.Subjects;

    /// <summary>
    /// Plays the reference, but fails with a transient transport error with probability p (seeded). Thread safe.
    /// </summary>
    public sealed class Flaky : BehaviorModel
    {
        private readonly double _Probability;
        private readonly SeededRandom _Random;
        private readonly object _Lock = new object();

        /// <inheritdoc />
        public override string Name
        {
            get { return "Flaky"; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="probability">Failure probability, 0 to 1.</param>
        /// <param name="seed">Seed.</param>
        public Flaky(double probability, ulong seed)
        {
            _Probability = probability;
            _Random = new SeededRandom(seed);
        }

        /// <inheritdoc />
        public override SubjectResponse Respond(SubjectRequest request, ReferenceLookup? lookup)
        {
            double roll;
            lock (_Lock) roll = _Random.NextDouble();
            if (roll < _Probability) throw new SubjectException("HTTP 503 from the stub model (Flaky)", 503, true);
            return base.Respond(request, lookup);
        }
    }
}
