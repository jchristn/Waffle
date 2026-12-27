namespace Waffle.Benchmarks.Text
{
    using System;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;

    /// <summary>
    /// A word with the marks that the sentence splitter gives it.
    /// </summary>
    internal sealed class PunktToken
    {
        internal const string Number = "##number##";

        private static readonly Regex _Numeric = PythonText.Pattern(@"^-?[\.,]?\d[\d,\.-]*\.?$");
        private static readonly Regex _Ellipsis = PythonText.Pattern(@"^\.\.+$");
        private static readonly Regex _Initial = PythonText.Pattern(@"^(?:[\p{L}\p{Nl}\p{No}_])\.$");

        internal string Text { get; }

        internal string Type { get; }

        internal bool SentenceBreak { get; set; } = false;

        internal bool Abbreviation { get; set; } = false;

        internal bool EndsWithPeriod
        {
            get { return Text.EndsWith('.'); }
        }

        internal bool IsEllipsis
        {
            get { return _Ellipsis.IsMatch(Text); }
        }

        internal bool IsInitial
        {
            get { return _Initial.IsMatch(Text); }
        }

        internal bool FirstUpper
        {
            get { return PythonText.IsUpper(Text.EnumerateRunes().First()); }
        }

        internal bool FirstLower
        {
            get { return PythonText.IsLower(Text.EnumerateRunes().First()); }
        }

        internal string TypeWithoutPeriod
        {
            get { return Type.Length > 1 && Type.EndsWith('.') ? Type.Substring(0, Type.Length - 1) : Type; }
        }

        internal string TypeWithoutSentencePeriod
        {
            get { return SentenceBreak ? TypeWithoutPeriod : Type; }
        }

        internal PunktToken(string text)
        {
            ArgumentException.ThrowIfNullOrEmpty(text);
            Text = text;
            Type = _Numeric.Replace(text.ToLowerInvariant(), Number);
        }
    }
}
