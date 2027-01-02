namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Execution;

    /// <summary>
    /// Calls the named checker (CheckSpec.Checker) registered in the context's CheckerRegistry. Results with no id
    /// get the spec id; GradedBy defaults to "checker"; Required and Group are copied from the spec when the
    /// checker leaves Group unset. Thread safe (stateless).
    /// </summary>
    public class CheckerGrader : IGrader
    {
        /// <inheritdoc />
        public string Type
        {
            get { return "checker"; }
        }

        /// <inheritdoc />
        public Task<List<CheckResult>> GradeAsync(GradingContext context, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(context);
            List<CheckResult> ret = new List<CheckResult>();
            foreach (CheckSpec spec in context.Spec.Checks)
            {
                token.ThrowIfCancellationRequested();
                ICaseChecker? checker = context.Checkers.Find(spec.Checker ?? "");
                if (checker == null)
                    throw new GraderException("Check '" + spec.Id + "' names unknown checker '" + spec.Checker + "'. Registered checkers: " + String.Join(", ", context.Checkers.Names) + ".");
                SessionTranscript? session = ResponseText.SelectSession(context.Transcript, spec);
                string? text = ResponseText.SelectText(context.Transcript, spec, context.Case);
                if (session == null || text == null)
                {
                    ret.Add(CheckResults.NoResponse(spec, Type));
                    continue;
                }
                CheckerContext cc = new CheckerContext { Case = context.Case, Check = spec, Response = text, Session = session, Transcript = context.Transcript, Phrases = context.Phrases };
                List<CheckResult> results = checker.Check(cc) ?? new List<CheckResult>();
                foreach (CheckResult r in results)
                {
                    if (String.IsNullOrEmpty(r.Id)) r.Id = spec.Id;
                    if (String.IsNullOrEmpty(r.GradedBy)) r.GradedBy = Type;
                    if (!spec.Required) r.Required = false;
                    if (r.Group == null) r.Group = spec.Group;
                    r.Evidence = ResponseText.Evidence(r.Evidence);
                    ret.Add(r);
                }
            }
            return Task.FromResult(ret);
        }
    }
}
