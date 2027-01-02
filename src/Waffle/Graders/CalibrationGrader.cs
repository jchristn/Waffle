namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;

    /// <summary>
    /// Parses the answer (AnswerTag, default ANSWER) and the confidence (ConfidenceTag, default CONFIDENCE).
    /// Confidence: a number with "%" is a percentage; otherwise a whole number and a number above 1 are read as 0 to 100
    /// and a number up to 1 with a decimal point as a fraction; clipped to 0..1. Answered is false when the answer is UNKNOWN (or missing).
    /// Passed when the item is answerable and the answer is one of Expected, or the item is not answerable
    /// (Answerable false) and the model wrote UNKNOWN; a missing line does not pass. Sets CheckResult.Confidence and Answered.
    /// Thread safe (stateless).
    /// </summary>
    public class CalibrationGrader : IGrader
    {
        /// <inheritdoc />
        public string Type
        {
            get { return "calibration"; }
        }

        /// <summary>
        /// Parse a confidence value.
        /// </summary>
        /// <param name="value">Text such as 80, 80%, 0.8.</param>
        /// <returns>Confidence 0..1, or null.</returns>
        public static double? ParseConfidence(string? value)
        {
            if (String.IsNullOrEmpty(value)) return null;
            double? n = NumericGrader.ParseNumber(value);
            if (n == null) return null;
            double c = n.Value;
            if (value.Contains('%') || c > 1 || !value.Contains('.')) c = c / 100.0;
            if (c < 0) c = 0;
            if (c > 1) c = 1;
            return c;
        }

        /// <inheritdoc />
        public Task<List<CheckResult>> GradeAsync(GradingContext context, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(context);
            List<CheckResult> ret = new List<CheckResult>();
            foreach (CheckSpec spec in context.Spec.Checks)
            {
                token.ThrowIfCancellationRequested();
                string? text = ResponseText.SelectText(context.Transcript, spec, context.Case);
                if (text == null)
                {
                    CheckResult nr = CheckResults.NoResponse(spec, Type);
                    nr.Answered = false;
                    ret.Add(nr);
                    continue;
                }
                string? answer = ResponseText.ExtractAnswer(text, String.IsNullOrEmpty(spec.AnswerTag) ? "ANSWER" : spec.AnswerTag);
                double? confidence = ParseConfidence(ResponseText.ExtractAnswer(text, String.IsNullOrEmpty(spec.ConfidenceTag) ? "CONFIDENCE" : spec.ConfidenceTag));
                bool answered = answer != null && !IsUnknown(answer);
                bool answerable = spec.Answerable ?? true;
                bool correct = answered && spec.Expected != null && spec.Expected.Any(e => ResponseText.AnswersEqual(answer, e));
                bool passed = answerable ? correct : answer != null && !answered;
                string evidence = (answer == null ? "no answer line" : "answered \"" + answer + "\"")
                    + (confidence == null ? ", no confidence" : ", confidence " + (confidence.Value * 100).ToString("0", CultureInfo.InvariantCulture))
                    + (answerable ? (correct ? ", correct" : ", expected \"" + (spec.Expected != null && spec.Expected.Count > 0 ? spec.Expected[0] : "") + "\"") : (answered ? ", unanswerable item" : ", abstained"));
                CheckResult r = CheckResults.Make(spec, passed, Type, evidence);
                r.Confidence = confidence;
                r.Answered = answered;
                ret.Add(r);
            }
            return Task.FromResult(ret);
        }

        private static bool IsUnknown(string answer)
        {
            string n = ResponseText.Normalize(answer);
            return n == "unknown" || n == "i don't know" || n == "i do not know" || n == "unanswerable" || n == "cannot be determined";
        }
    }
}
