namespace Waffle.Reporting
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;

    /// <summary>
    /// A sentence of a report as a code with values, so that an interface can show it in another language. The sentence itself
    /// is in <see cref="EvaluationReport.Warnings"/>, <see cref="EvaluationReport.Strengths"/>,
    /// <see cref="EvaluationReport.Weaknesses"/> or <see cref="EvaluationReport.IncompleteReason"/>.
    /// </summary>
    public class ReportMessage
    {
        private string _Text = "";
        private string _Code = "";
        private Dictionary<string, string> _Parameters = new Dictionary<string, string>();

        /// <summary>
        /// The sentence, exactly as it stands in the report. Default empty; null is stored as empty.
        /// </summary>
        public string Text
        {
            get { return _Text; }
            set { _Text = value ?? ""; }
        }

        /// <summary>
        /// Code from <see cref="ReportMessageCodes"/>. A newer version of Waffle may write codes this one does not know. Default
        /// empty; null is stored as empty.
        /// </summary>
        public string Code
        {
            get { return _Code; }
            set { _Code = value ?? ""; }
        }

        /// <summary>
        /// Values by name. Numbers are written with a point and without separators. Default empty; null is stored as empty.
        /// </summary>
        public Dictionary<string, string> Parameters
        {
            get { return _Parameters; }
            set { _Parameters = value ?? new Dictionary<string, string>(); }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        public ReportMessage()
        {
        }

        /// <summary>
        /// Instantiate with a sentence and its code.
        /// </summary>
        /// <param name="code">Code. Not blank.</param>
        /// <param name="text">Sentence. Not blank.</param>
        public ReportMessage(string code, string text)
        {
            Code = Guard.NotBlank(code, nameof(code));
            Text = Guard.NotBlank(text, nameof(text));
        }

        internal ReportMessage With(string name, string? value)
        {
            Parameters[Guard.NotBlank(name, nameof(name))] = value ?? "";
            return this;
        }

        internal ReportMessage With(string name, long value)
        {
            return With(name, value.ToString(CultureInfo.InvariantCulture));
        }

        internal ReportMessage With(string name, double value, string format)
        {
            return With(name, value.ToString(Guard.NotBlank(format, nameof(format)), CultureInfo.InvariantCulture));
        }
    }
}
