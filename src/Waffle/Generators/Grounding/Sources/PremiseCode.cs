namespace Waffle.Generators.Grounding.Sources
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Generators.Code.Script;
    using Waffle.Generators.Mixed;
    using Waffle.Hashing;

    /// <summary>
    /// A short Python function, a call of it, and what the call returns. The interpreter for scripts runs it.
    /// </summary>
    internal sealed class PremiseCode
    {
        internal string Source { get; }

        internal string Call { get; }

        internal int Result { get; }

        private PremiseCode(string source, string call, int result)
        {
            Source = source;
            Call = call;
            Result = result;
        }

        internal static PremiseCode Create(SeededRandom random, int level)
        {
            ArgumentNullException.ThrowIfNull(random);
            for (int attempt = 0; attempt < 500; attempt++)
            {
                string source;
                string function;
                string arguments;
                switch (level)
                {
                    case 1:
                        function = "shipping_fee";
                        int limit = random.Range(4, 15);
                        source = "def shipping_fee(weight, express):\n    fee = " + random.Range(3, 9) + "\n    if weight > " + limit + ":\n        fee = fee + " + random.Range(2, 7) + "\n    if express:\n        fee = fee * 2\n    return fee";
                        arguments = (limit + random.Range(-2, 2)) + ", " + (random.Next(2) == 0 ? "true" : "false");
                        break;
                    case 2:
                        function = "late_fee";
                        int free = random.Range(2, 5);
                        source = "def late_fee(days, member):\n    fee = 0\n    for day in range(1, days + 1):\n        if day > " + free + ":\n            fee += " + random.Range(3, 8) + "\n        else:\n            fee += 1\n    if member and fee > " + random.Range(20, 40) + ":\n        fee -= " + random.Range(4, 12) + "\n    return fee";
                        arguments = (free + random.Range(3, 8)) + ", " + (random.Next(3) > 0 ? "true" : "false");
                        break;
                    case 3:
                        function = "points";
                        int least = random.Range(20, 40);
                        source = "def points(orders):\n    total = 0\n    streak = 0\n    for amount in orders:\n        if amount >= " + least + ":\n            streak += 1\n            total += amount // " + random.Range(6, 12) + " + streak\n        else:\n            streak = 0\n    return total";
                        arguments = List(Enumerable.Range(0, 7).Select(i => i == 2 ? least : random.Range(least - 15, least + 40)));
                        break;
                    case 4:
                        function = "stock_left";
                        source = "def stock_left(start, orders):\n    left = start\n    waiting = []\n    for n in orders:\n        if n <= left:\n            left -= n\n        else:\n            waiting.append(n)\n        if left < " + random.Range(8, 14) + ":\n            left += " + random.Range(15, 25) + "\n    for n in sorted(waiting):\n        if n <= left:\n            left -= n\n    return left + len(waiting)";
                        arguments = random.Range(25, 45) + ", " + List(Enumerable.Range(0, 9).Select(i => random.Range(6, 38)));
                        break;
                    default:
                        function = "score";
                        int part = random.Range(3, 5);
                        int most = random.Range(18, 28);
                        source = "def grade(n):\n    if n % " + part + " == 0:\n        return n // " + part + "\n    if n > " + most + ":\n        return grade(n - " + most + ") + 1\n    return n % " + random.Range(6, 9) + "\n\n\ndef score(values):\n    total = 0\n    last = 0\n    for i, n in enumerate(values):\n        g = grade(n)\n        if g == last:\n            total -= g\n        elif i % 2 == 0:\n            total += g * 2\n        else:\n            total += g\n        last = g\n        if total > " + random.Range(35, 50) + ":\n            total -= " + random.Range(10, 20) + "\n    return total";
                        arguments = List(Enumerable.Range(0, 11).Select(i => random.Range(5, 75)));
                        break;
                }
                string result = ScriptHost.Run(source, function, "[" + arguments + "]");
                if (Int32.TryParse(result, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out int value) && value > 3) return new PremiseCode(source, function + "(" + arguments.Replace("true", "True", StringComparison.Ordinal).Replace("false", "False", StringComparison.Ordinal) + ")", value);
            }
            throw new InvalidOperationException("No function found for level " + MixedCase.Int(level) + ".");
        }

        private static string List(IEnumerable<int> numbers)
        {
            return "[" + String.Join(", ", numbers) + "]";
        }
    }
}
