namespace Waffle.Runner.Policy
{
    using System;
    using Waffle.Subjects;

    /// <summary>
    /// The result of checking a subject: a refusal, or a specification built from the policy. Immutable.
    /// </summary>
    public class RunnerResolvedSubject
    {
        /// <summary>
        /// Decision.
        /// </summary>
        public RunnerDecision Decision { get; }

        /// <summary>
        /// Specification for SubjectFactory, or null when refused.
        /// </summary>
        public SubjectSpec? Spec { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="decision">Decision. Not null.</param>
        /// <param name="spec">Specification; required when allowed.</param>
        /// <exception cref="ArgumentNullException">Decision is null, or the specification is missing.</exception>
        public RunnerResolvedSubject(RunnerDecision decision, SubjectSpec? spec)
        {
            ArgumentNullException.ThrowIfNull(decision);
            if (decision.Allowed) ArgumentNullException.ThrowIfNull(spec);
            Decision = decision;
            Spec = decision.Allowed ? spec : null;
        }
    }
}
