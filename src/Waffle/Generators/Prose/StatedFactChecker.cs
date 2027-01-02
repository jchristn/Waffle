namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Graders;

    /// <summary>
    /// statedFact: the reply gives a fact in its present form, and gives no value that was replaced as if it still held. Args: "value", one
    /// accepted value per line; "old", the replaced values, one per line; "topic", keywords of what the value is about. A replaced value counts
    /// only in a statement about the topic, and with "near" set to true the present one does too. A value is name:, number:, span: or date: and
    /// the value, which is found in any notation. "Was 8080, now 8443" mentions 8080 as history, which is right. Thread safe (stateless).
    /// </summary>
    public class StatedFactChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "statedFact";

        // A statement that goes on with the subject of the one before it.
        private static readonly Regex _GoesOn = new Regex(@"^\W*(?:it|its|this|that|these|those|they|he|she|the\s+(?:new|previous|old|date|deadline|amount|figure|total|value|number))\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string wanted = ProseArgs.Need(context, "value");
            List<string> values = ProseArgs.Lines(context, "value");
            string? topic = ProseArgs.Get(context, "topic");
            bool near = topic != null && String.Equals(ProseArgs.Get(context, "near"), "true", StringComparison.OrdinalIgnoreCase);
            List<TextUnit> units = UnitReader.Read(context.Response);

            string? found = null;
            bool past = false;
            foreach (TextUnit unit in units)
            {
                if (near && !IsAbout(units, unit, topic!)) continue;
                foreach (TextMark mark in values.SelectMany(v => ValueFinder.Find(unit.Text, v)))
                {
                    if (PastReader.IsPast(unit, mark, true)) past = true;
                    else found = found ?? unit.Text;
                }
            }
            foreach (string old in ProseArgs.Lines(context, "old"))
            {
                foreach (TextUnit unit in units)
                {
                    if (topic != null && !IsAbout(units, unit, topic)) continue;
                    foreach (TextMark mark in ValueFinder.Find(unit.Text, old))
                        if (!PastReader.IsPast(unit, mark, false)) return ProseArgs.Result(context, false, "gives a replaced value as present: " + ResponseText.Quote(unit.Text));
                }
            }
            if (found != null) return ProseArgs.Result(context, true, "stated: " + ResponseText.Quote(found));
            return ProseArgs.Result(context, false, past ? "the present value is mentioned only as one that no longer holds" : "not stated: " + wanted.Replace('\n', ' '));
        }

        private static bool IsAbout(List<TextUnit> units, TextUnit unit, string topic)
        {
            if (ResponseText.ContainsKeyword(unit.Text, topic) || unit.Above.Any(a => ResponseText.ContainsKeyword(a, topic)) || unit.Columns.Any(c => ResponseText.ContainsKeyword(c, topic))) return true;
            return unit.Previous >= 0 && _GoesOn.IsMatch(unit.Text) && ResponseText.ContainsKeyword(units[unit.Previous].Text, topic);
        }
    }
}
