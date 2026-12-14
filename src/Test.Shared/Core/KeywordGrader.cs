namespace Test.Shared.Core
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Graders;

    /// <summary>
    /// A minimal custom grader for library tests: each check passes when the last response of its session contains
    /// CheckSpec.Value (case-insensitive).
    /// </summary>
    public sealed class KeywordGrader : IGrader
    {
        /// <inheritdoc />
        public string Type
        {
            get { return "keyword"; }
        }

        /// <inheritdoc />
        public Task<List<CheckResult>> GradeAsync(GradingContext context, CancellationToken token)
        {
            List<CheckResult> ret = new List<CheckResult>();
            foreach (CheckSpec spec in context.Spec.Checks)
            {
                SessionTranscript? s = spec.Session < context.Transcript.Sessions.Count ? context.Transcript.Sessions[spec.Session] : null;
                string text = s != null && s.TurnResponses.Count > 0 ? s.TurnResponses.Last() : "";
                bool ok = text.IndexOf(spec.Value ?? "", StringComparison.OrdinalIgnoreCase) >= 0;
                ret.Add(new CheckResult { Id = spec.Id, Status = ok ? CheckStatusEnum.Passed : CheckStatusEnum.Failed, GradedBy = Type, Required = spec.Required, Evidence = ok ? null : "missing " + spec.Value });
            }
            return Task.FromResult(ret);
        }
    }
}
