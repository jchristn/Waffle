namespace Waffle.Generators.Reasoning.Contest
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    /// <summary>
    /// A problem, its answer as a fraction in lowest terms, and the answer that a usual slip gives.
    /// </summary>
    internal sealed class ContestProblem
    {
        internal string Text { get; }

        internal long Top { get; }

        internal long Bottom { get; }

        internal string Slip { get; }

        internal bool Fraction { get; }

        internal ContestProblem(string text, long answer, long slip)
        {
            Text = text;
            Top = answer;
            Bottom = 1;
            Slip = (slip == answer ? answer + 1 : slip).ToString(CultureInfo.InvariantCulture);
        }

        internal ContestProblem(string text, long top, long bottom, long slipTop, long slipBottom)
        {
            Text = text;
            long g = ContestMath.Gcd(top, bottom);
            Top = top / g;
            Bottom = bottom / g;
            Fraction = true;
            bool same = slipTop * bottom == top * slipBottom;
            Slip = (same ? slipTop + 1 : slipTop).ToString(CultureInfo.InvariantCulture) + "/" + slipBottom.ToString(CultureInfo.InvariantCulture);
        }

        internal string Answer
        {
            get { return Top.ToString(CultureInfo.InvariantCulture) + (Bottom == 1 ? "" : "/" + Bottom.ToString(CultureInfo.InvariantCulture)); }
        }
    }
}
