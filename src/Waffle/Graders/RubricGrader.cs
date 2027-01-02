namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Judging;

    /// <summary>
    /// Sends the response and one criterion to the judge; one check per criterion. Without a judge every check
    /// is NotGraded. The judge context is Args["context"] when set, otherwise the user prompt of the turn.
    /// Results are marked Judged. A judge failure makes the check NotGraded. Thread safe (stateless).
    /// </summary>
    public class RubricGrader : IGrader
    {
        /// <inheritdoc />
        public string Type
        {
            get { return "rubric"; }
        }

        /// <inheritdoc />
        public async Task<List<CheckResult>> GradeAsync(GradingContext context, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(context);
            List<CheckResult> ret = new List<CheckResult>();
            foreach (CheckSpec spec in context.Spec.Checks)
            {
                token.ThrowIfCancellationRequested();
                if (String.IsNullOrEmpty(spec.Criterion)) throw new GraderException("rubric check '" + spec.Id + "' needs Criterion.");
                if (context.Judge == null)
                {
                    ret.Add(CheckResults.NotGraded(spec, Type, "no judge configured"));
                    continue;
                }
                string? text = ResponseText.SelectText(context.Transcript, spec, context.Case);
                if (text == null)
                {
                    ret.Add(CheckResults.NoResponse(spec, Type));
                    continue;
                }
                string ctx = "";
                string? argContext;
                if (spec.Args != null && spec.Args.TryGetValue("context", out argContext) && argContext != null) ctx = argContext;
                else
                {
                    int turn = ResponseText.SelectTurnIndex(context.Transcript, spec, context.Case);
                    if (spec.Session >= 0 && spec.Session < context.Case.Sessions.Count && turn >= 0 && turn < context.Case.Sessions[spec.Session].Turns.Count)
                    {
                        TurnScript script = context.Case.Sessions[spec.Session].Turns[turn];
                        ctx = script.User;
                        // What a user with branches said stands in the transcript only.
                        if (script.Branches != null) ctx = ResponseText.SelectSession(context.Transcript, spec)?.Messages.Where(m => m.Role == MessageRoleEnum.User).Skip(turn).FirstOrDefault()?.Content ?? ctx;
                    }
                }
                JudgePanel panel = context.Panel ?? new JudgePanel { Judge = context.Judge };
                ret.Add(await panel.GradeAsync(spec, Type, spec.Criterion, ctx, text, token).ConfigureAwait(false));
            }
            return ret;
        }
    }
}
