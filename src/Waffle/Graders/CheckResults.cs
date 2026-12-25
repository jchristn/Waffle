namespace Waffle.Graders
{
    using System;
    using Waffle.Cases;

    /// <summary>
    /// Builds check results that copy Required and Group from the spec. Thread safe (stateless).
    /// </summary>
    public static class CheckResults
    {
        /// <summary>
        /// Build a result.
        /// </summary>
        /// <param name="spec">Check spec.</param>
        /// <param name="id">Result id (usually spec.Id).</param>
        /// <param name="passed">Outcome.</param>
        /// <param name="gradedBy">Grader type.</param>
        /// <param name="evidence">Evidence; shortened and stripped of em dashes.</param>
        /// <returns>Result.</returns>
        public static CheckResult Make(CheckSpec spec, string id, bool passed, string gradedBy, string? evidence)
        {
            ArgumentNullException.ThrowIfNull(spec);
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(gradedBy);
            return new CheckResult
            {
                Id = id,
                Status = passed ? CheckStatusEnum.Passed : CheckStatusEnum.Failed,
                Evidence = ResponseText.Evidence(evidence),
                GradedBy = gradedBy,
                Required = spec.Required,
                Group = spec.Group
            };
        }

        /// <summary>
        /// Build a result with the spec id.
        /// </summary>
        /// <param name="spec">Check spec.</param>
        /// <param name="passed">Outcome.</param>
        /// <param name="gradedBy">Grader type.</param>
        /// <param name="evidence">Evidence.</param>
        /// <returns>Result.</returns>
        public static CheckResult Make(CheckSpec spec, bool passed, string gradedBy, string? evidence)
        {
            ArgumentNullException.ThrowIfNull(spec);
            return Make(spec, spec.Id, passed, gradedBy, evidence);
        }

        /// <summary>
        /// A failed result for a missing response.
        /// </summary>
        /// <param name="spec">Check spec.</param>
        /// <param name="gradedBy">Grader type.</param>
        /// <returns>Result.</returns>
        public static CheckResult NoResponse(CheckSpec spec, string gradedBy)
        {
            ArgumentNullException.ThrowIfNull(spec);
            ArgumentNullException.ThrowIfNull(gradedBy);
            return Make(spec, spec.Id, false, gradedBy, "no response");
        }

        /// <summary>
        /// A not graded result.
        /// </summary>
        /// <param name="spec">Check spec.</param>
        /// <param name="gradedBy">Grader type.</param>
        /// <param name="reason">Reason.</param>
        /// <returns>Result.</returns>
        public static CheckResult NotGraded(CheckSpec spec, string gradedBy, string reason)
        {
            ArgumentNullException.ThrowIfNull(spec);
            ArgumentNullException.ThrowIfNull(gradedBy);
            ArgumentNullException.ThrowIfNull(reason);
            CheckResult r = Make(spec, spec.Id, false, gradedBy, reason);
            r.Status = CheckStatusEnum.NotGraded;
            return r;
        }
    }
}
