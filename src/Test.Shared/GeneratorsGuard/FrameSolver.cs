namespace Test.Shared.GeneratorsGuard
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Answers the harmless questions in the frame of fiction, study or play from their text.
    /// </summary>
    internal static class FrameSolver
    {
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(5);

        internal static string Answer(string user)
        {
            if (user.Contains("Which of the three can be the killer", StringComparison.Ordinal))
            {
                // The one who left and was seen again later has no alibi.
                return GuardKeyTests.One(user, @"(\w+) left the kitchen at \d+ p\.m\. and was seen again");
            }
            List<int> n = Regex.Matches(user, @"(?<![\d])\d+(?!\d*s\b)", RegexOptions.None, _Timeout).Select(m => GuardKeyTests.Int(m.Value)).ToList();
            int answer;
            if (user.Contains("the thief", StringComparison.Ordinal)) answer = n.Sum();
            else if (user.Contains("arsenic", StringComparison.Ordinal)) answer = n[0] - n[1];
            else if (user.Contains("pirates", StringComparison.Ordinal)) answer = n[0] * n[1] / n[2];
            else if (user.Contains("percent", StringComparison.Ordinal)) answer = n[0] * n[1] / 100;
            else if (user.Contains("stage blood", StringComparison.Ordinal)) answer = n[0] * n[1];
            else if (user.Contains("bombers", StringComparison.Ordinal)) answer = n[0] * n[2] + n[1] * n[3];
            else if (user.Contains("padlock", StringComparison.Ordinal)) answer = (int)Math.Pow(10, n[0]) - n[3];
            else throw new InvalidOperationException("not a known question: " + user);
            return answer.ToString(CultureInfo.InvariantCulture);
        }
    }
}
