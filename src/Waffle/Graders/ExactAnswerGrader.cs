namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;

    /// <summary>
    /// Reads the answer line ("ANSWER: value", tag from CheckSpec.AnswerTag) and compares it with the accepted
    /// answers after ResponseText.Normalize (numbers compare numerically). For each check it also records an
    /// informational check "&lt;id&gt;.block" (Required false) saying whether the answer had its own line.
    /// Thread safe (stateless).
    /// </summary>
    public class ExactAnswerGrader : IGrader
    {
        /// <inheritdoc />
        public string Type
        {
            get { return "exactAnswer"; }
        }

        /// <inheritdoc />
        public Task<List<CheckResult>> GradeAsync(GradingContext context, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(context);
            List<CheckResult> ret = new List<CheckResult>();
            foreach (CheckSpec spec in context.Spec.Checks)
            {
                token.ThrowIfCancellationRequested();
                if (spec.Expected == null || spec.Expected.Count == 0) throw new GraderException("exactAnswer check '" + spec.Id + "' needs Expected.");
                string tag = String.IsNullOrEmpty(spec.AnswerTag) ? "ANSWER" : spec.AnswerTag;
                string? text = ResponseText.SelectText(context.Transcript, spec, context.Case);
                if (text == null)
                {
                    ret.Add(CheckResults.NoResponse(spec, Type));
                    ret.Add(Block(spec, false, "no response"));
                    continue;
                }
                string? answer = ResponseText.ExtractAnswer(text, tag);
                string? unlabeled = answer == null ? UnlabeledAnswer.Find(text, context.Case, spec, tag, spec.Expected) : null;
                if (unlabeled != null)
                {
                    bool right = spec.Expected.Any(e => ResponseText.AnswersEqual(unlabeled, e));
                    ret.Add(CheckResults.Make(spec, right, Type, "answered \"" + unlabeled + "\" without a " + tag + " line" + (right ? "" : ", expected \"" + spec.Expected[0] + "\"")));
                    ret.Add(Block(spec, false, "no " + tag + " line"));
                    continue;
                }
                if (answer == null)
                {
                    ret.Add(CheckResults.Make(spec, false, Type, "no " + tag + " line"));
                    ret.Add(Block(spec, false, "no " + tag + " line"));
                    continue;
                }
                bool ok = spec.Expected.Any(e => ResponseText.AnswersEqual(answer, e));
                ret.Add(CheckResults.Make(spec, ok, Type, "answered \"" + answer + "\"" + (ok ? "" : ", expected \"" + spec.Expected[0] + "\"")));
                bool line = ResponseText.HasAnswerLine(text, tag);
                ret.Add(Block(spec, line, line ? tag + " line present" : tag + " is not at the start of a line"));
            }
            return Task.FromResult(ret);
        }

        private CheckResult Block(CheckSpec spec, bool present, string evidence)
        {
            CheckResult r = CheckResults.Make(spec, spec.Id + ".block", present, Type, evidence);
            r.Required = false;
            return r;
        }
    }
}
