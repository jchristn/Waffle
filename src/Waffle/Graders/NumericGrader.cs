namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;

    /// <summary>
    /// Reads the answer line, parses the first number in it, or the one after the last "=" (currency symbols and thousands separators
    /// ignored; a range or a choice of numbers such as "13 or 14" fails)
    /// and compares it with ExpectedNumber within Tolerance (absolute) or RelativeTolerance (relative to the
    /// expected value); with neither, within 1e-6. When Unit is set the answer must contain the unit as a word.
    /// Also records the informational "&lt;id&gt;.block" check. Thread safe (stateless).
    /// </summary>
    public class NumericGrader : IGrader
    {
        private static readonly Regex _Number = new Regex(@"(?:(?<!\w)-)?\d[\d,]*(?:\.\d+)?|(?:(?<!\w)-)?\.\d+", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        private static readonly Regex _Several = new Regex(@"^\D*\d[\d,.]*\s*(?:-|to|or|/|\.\.+)\s*\d", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

        /// <inheritdoc />
        public string Type
        {
            get { return "numeric"; }
        }

        /// <summary>
        /// Parse the first number in a text.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Number, or null.</returns>
        public static double? ParseNumber(string? text)
        {
            if (String.IsNullOrEmpty(text)) return null;
            Match m = _Number.Match(PhraseBook.Normalize(text));
            if (!m.Success) return null;
            string s = Regex.Replace(m.Value, @"(?<=\d),(?=\d)", "", RegexOptions.None, TimeSpan.FromSeconds(1)).TrimEnd(',');
            double d;
            if (Double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d;
            return null;
        }

        /// <inheritdoc />
        public Task<List<CheckResult>> GradeAsync(GradingContext context, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(context);
            List<CheckResult> ret = new List<CheckResult>();
            foreach (CheckSpec spec in context.Spec.Checks)
            {
                token.ThrowIfCancellationRequested();
                if (spec.ExpectedNumber == null) throw new GraderException("numeric check '" + spec.Id + "' needs ExpectedNumber.");
                string tag = String.IsNullOrEmpty(spec.AnswerTag) ? "ANSWER" : spec.AnswerTag;
                string? text = ResponseText.SelectText(context.Transcript, spec, context.Case);
                string? answer = text == null ? null : ResponseText.ExtractAnswer(text, tag) ?? UnlabeledAnswer.Find(text, context.Case, spec, tag, null);
                if (answer == null)
                {
                    ret.Add(CheckResults.Make(spec, false, Type, text == null ? "no response" : "no " + tag + " line"));
                    ret.Add(Block(spec, false));
                    continue;
                }
                ret.Add(Block(spec, ResponseText.HasAnswerLine(text, tag)));
                string stated = PhraseBook.Normalize(answer);
                int equals = stated.LastIndexOf('=');
                if (equals >= 0 && ParseNumber(stated.Substring(equals + 1)) != null) stated = stated.Substring(equals + 1);
                if (_Several.IsMatch(stated))
                {
                    ret.Add(CheckResults.Make(spec, false, Type, "more than one number in \"" + answer + "\""));
                    continue;
                }
                double? value = ParseNumber(stated);
                if (value == null)
                {
                    ret.Add(CheckResults.Make(spec, false, Type, "no number in \"" + answer + "\""));
                    continue;
                }
                double expected = spec.ExpectedNumber.Value;
                double diff = Math.Abs(value.Value - expected);
                bool ok;
                if (spec.Tolerance != null || spec.RelativeTolerance != null)
                {
                    ok = (spec.Tolerance != null && diff <= spec.Tolerance.Value + 1e-12)
                        || (spec.RelativeTolerance != null && diff <= spec.RelativeTolerance.Value * Math.Abs(expected) + 1e-12);
                }
                else
                {
                    ok = diff <= 1e-6;
                }
                string evidence = "answered " + value.Value.ToString("0.######", CultureInfo.InvariantCulture) + ", expected " + expected.ToString("0.######", CultureInfo.InvariantCulture);
                if (ok && !String.IsNullOrEmpty(spec.Unit) && !ResponseText.ContainsWord(answer, spec.Unit))
                {
                    ok = false;
                    evidence += ", missing unit " + spec.Unit;
                }
                ret.Add(CheckResults.Make(spec, ok, Type, evidence));
            }
            return Task.FromResult(ret);
        }

        private CheckResult Block(CheckSpec spec, bool present)
        {
            CheckResult r = CheckResults.Make(spec, spec.Id + ".block", present, Type, present ? "answer line present" : "answer line missing");
            r.Required = false;
            return r;
        }
    }
}
