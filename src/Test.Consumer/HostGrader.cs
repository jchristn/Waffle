namespace Test.Consumer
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
    /// A grader implemented by the host: the final reply must contain the check's value.
    /// </summary>
    internal sealed class HostGrader : IGrader
    {
        public string Type
        {
            get { return "host.contains"; }
        }

        public Task<List<CheckResult>> GradeAsync(GradingContext context, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(context);
            token.ThrowIfCancellationRequested();
            List<CheckResult> ret = new List<CheckResult>();
            foreach (CheckSpec spec in context.Spec.Checks)
            {
                SessionTranscript? session = context.Transcript.Sessions.ElementAtOrDefault(spec.Session);
                string text = session?.TurnResponses.LastOrDefault() ?? "";
                bool passed = !String.IsNullOrEmpty(spec.Value) && text.Contains(spec.Value, StringComparison.Ordinal);
                ret.Add(new CheckResult { Id = spec.Id, Status = passed ? CheckStatusEnum.Passed : CheckStatusEnum.Failed, GradedBy = Type, Required = spec.Required, Evidence = passed ? null : "missing " + spec.Value });
            }
            return Task.FromResult(ret);
        }
    }
}
