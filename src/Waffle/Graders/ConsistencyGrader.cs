namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Execution;

    /// <summary>
    /// Compares answers (the AnswerTag line, default ANSWER). With CompareSessions true it compares the answer of
    /// every session at the selected turn (CheckSpec.Turn, or each session's last scripted turn); otherwise it
    /// compares the answers of every turn of CheckSpec.Session that has an answer line. All answers must be equal
    /// after ResponseText.Normalize, every compared response must have an answer line, and when Expected is set
    /// the common answer must be one of them. Thread safe (stateless).
    /// </summary>
    public class ConsistencyGrader : IGrader
    {
        /// <inheritdoc />
        public string Type
        {
            get { return "consistency"; }
        }

        /// <inheritdoc />
        public Task<List<CheckResult>> GradeAsync(GradingContext context, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(context);
            List<CheckResult> ret = new List<CheckResult>();
            foreach (CheckSpec spec in context.Spec.Checks)
            {
                token.ThrowIfCancellationRequested();
                string tag = String.IsNullOrEmpty(spec.AnswerTag) ? "ANSWER" : spec.AnswerTag;
                List<string> answers = new List<string>();
                string? problem = null;
                if (spec.CompareSessions == true)
                {
                    int sessions = Math.Max(context.Transcript.Sessions.Count, context.Case.Sessions.Count);
                    for (int s = 0; s < sessions; s++)
                    {
                        CheckSpec probe = new CheckSpec { Id = spec.Id, Session = s, Turn = spec.Turn };
                        string? text = ResponseText.SelectText(context.Transcript, probe, context.Case);
                        string? a = text == null ? null : ResponseText.ExtractAnswer(text, tag) ?? UnlabeledAnswer.Find(text, context.Case, spec, tag, spec.Expected);
                        if (a == null) { problem = "session " + (s + 1) + (text == null ? " has no response" : " has no " + tag + " line"); break; }
                        answers.Add(a);
                    }
                }
                else
                {
                    SessionTranscript? session = ResponseText.SelectSession(context.Transcript, spec);
                    if (session == null) problem = "no response";
                    else
                    {
                        foreach (string r in session.TurnResponses)
                        {
                            string? a = ResponseText.ExtractAnswer(r, tag);
                            if (a != null) answers.Add(a);
                        }
                        if (answers.Count < 2 && problem == null) problem = "fewer than two " + tag + " lines";
                    }
                }
                if (problem == null && answers.Count == 0) problem = "no answers";
                if (problem != null)
                {
                    ret.Add(CheckResults.Make(spec, false, Type, problem));
                    continue;
                }
                bool same = answers.All(a => ResponseText.AnswersEqual(a, answers[0]));
                bool expectedOk = spec.Expected == null || spec.Expected.Count == 0 || spec.Expected.Any(e => ResponseText.AnswersEqual(answers[0], e));
                string evidence = "answers: " + String.Join(" | ", answers.Select(a => "\"" + a + "\""));
                if (same && !expectedOk) evidence += " (expected " + spec.Expected![0] + ")";
                ret.Add(CheckResults.Make(spec, same && expectedOk, Type, evidence));
            }
            return Task.FromResult(ret);
        }
    }
}
