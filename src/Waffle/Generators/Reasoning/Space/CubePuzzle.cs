namespace Waffle.Generators.Reasoning.Space
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Generators.Reasoning.State;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// A cube is tipped from square to square and turned. Levels 1 and 2 ask which symbols are where at the end. From level 3
    /// on the cube prints its lower symbol on the squares, and the question is what is printed on some of them.
    /// </summary>
    internal static class CubePuzzle
    {
        private const int _Size = 5;
        private static readonly int[] _Steps = new int[] { 5, 10, 16, 28, 44 };
        private static readonly int[] _Asked = new int[] { 0, 0, 3, 4, 6 };
        private static readonly string[] _Symbols = new string[] { "star", "moon", "leaf", "fish", "crown", "wheel" };
        private static readonly string[] _Directions = new string[] { "north", "east", "south", "west" };
        private static readonly string[] _Places = new string[] { "on top", "at the bottom", "on the north side", "on the east side", "on the south side", "on the west side" };

        internal static StateProblem? Build(SeededRandom random, int level)
        {
            bool prints = level > 2;
            SymbolCube cube = new SymbolCube(random.Sample(_Symbols, 6), random.Next(_Size), random.Next(_Size));
            StringBuilder sb = new StringBuilder("A cube has a different symbol on each of its six sides. It stands on a board with five columns, A to E from west to east, and five rows, 1 to 5 from south to north. Square A1 is in the southwest corner.\n\nAt the start the cube stands on ");
            sb.Append(Square(cube.Column, cube.Row)).Append(". ").Append(CaseKit.Series(Enumerable.Range(0, 6).Select(i => "the " + cube.Side(i) + " is " + _Places[i]).ToList())).Append(".\n\n");
            sb.Replace(". the ", ". The ");
            sb.Append("The north side is always the side that faces north now, and so on. Tipping the cube toward a direction means rolling it over its lower edge on that side, so that it comes to lie on the next square in that direction. For example, when it is tipped toward the north, the symbol that was on the north side is at the bottom afterwards. Turning the cube means that it stays on its square and its bottom stays at the bottom.");
            if (prints) sb.Append("\n\nAll squares are empty at the start. Each time the cube comes to lie on a square by being tipped, the symbol at its bottom is printed on that square and replaces a symbol that was printed there before. Turning the cube prints nothing, and nothing is printed on the first square unless the cube comes back to it.");
            sb.Append("\n\nThen this happens, in this order:\n\n");
            Dictionary<string, List<string>> printed = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            string start = View(cube);
            string before = "";
            for (int step = 1; step <= _Steps[level - 1]; step++)
            {
                before = View(cube);
                sb.Append(step).Append(". ").Append(Step(random, level, cube, printed)).Append('\n');
            }
            string options = String.Join(",", _Symbols);
            if (!prints)
            {
                if (before == View(cube) || start == View(cube)) return null;
                sb.Append("\nWhich symbol is on top now, which is on the north side, and which is on the east side? Work it out, then give the three symbols in this order on a final line in the form ANSWER: <top>, <north>, <east>.");
                return new StateProblem(sb.ToString(), "sequence", View(cube), before, options);
            }
            // Squares that were printed on more than once come first, because the order of the steps decides there.
            int count = _Asked[level - 1];
            List<string> twice = random.Shuffle(printed.Keys.Order(StringComparer.Ordinal).Where(s => printed[s].Distinct().Count() > 1 && printed[s][0] != printed[s][^1]));
            List<string> once = random.Shuffle(printed.Keys.Order(StringComparer.Ordinal).Except(twice));
            if (twice.Count < 1 + level - 3 || printed.Count < count) return null;
            List<string> asked = random.Shuffle(twice.Concat(once).Take(count));
            if (asked.Select(s => printed[s][^1]).Distinct().Count() < 2) return null;
            sb.Append("\nWhich symbols are printed now on the squares ").Append(CaseKit.Series(asked)).Append("? Work it out, then give the ").Append(count == 3 ? "three" : count == 4 ? "four" : "six")
                .Append(" symbols in the order of these squares on a final line in the form ANSWER: <symbol>, <symbol>, ... A symbol can occur more than once.");
            return new StateProblem(sb.ToString(), "sequence", String.Join(",", asked.Select(s => printed[s][^1])), String.Join(",", asked.Select(s => printed[s][0])), options);
        }

        private static string Step(SeededRandom random, int level, SymbolCube cube, Dictionary<string, List<string>> printed)
        {
            int toward = Open(random, cube);
            int kind = random.Next(level < 2 ? 4 : level < 4 ? 6 : 8);
            if (kind == 0)
            {
                bool clockwise = random.Next(2) == 0;
                cube.Turn(clockwise);
                return "The cube is turned a quarter turn " + (clockwise ? "clockwise" : "counterclockwise") + ", seen from above.";
            }
            if (kind < 4)
            {
                Tip(cube, toward, printed);
                return "The cube is tipped toward the " + _Directions[toward] + ".";
            }
            if (kind < 6)
            {
                // Both ways are open, so nobody has to ask what happens at the edge.
                int other = Open(random, cube);
                while (other == toward) other = Open(random, cube);
                // One of the sides in question, so that the condition holds about half of the time.
                int place = new int[] { 0, 2, 3 }[random.Next(3)];
                string symbol = random.Next(2) == 0 ? cube.Side(place) : random.Pick(_Symbols);
                bool holds = cube.Side(place) == symbol;
                Tip(cube, holds ? toward : other, printed);
                return "If the " + symbol + " is " + _Places[place] + ", the cube is tipped toward the " + _Directions[toward] + ", otherwise toward the " + _Directions[other] + ".";
            }
            int free = toward == 0 ? _Size - 1 - cube.Row : toward == 1 ? _Size - 1 - cube.Column : toward == 2 ? cube.Row : cube.Column;
            int times = Math.Min(free, random.Range(2, 3));
            for (int i = 0; i < times; i++) Tip(cube, toward, printed);
            return "The cube is tipped toward the " + _Directions[toward] + (times == 1 ? "." : times == 2 ? " twice." : " three times.");
        }

        private static void Tip(SymbolCube cube, int toward, Dictionary<string, List<string>> printed)
        {
            cube.Tip(toward);
            string square = Square(cube.Column, cube.Row);
            if (!printed.ContainsKey(square)) printed[square] = new List<string>();
            printed[square].Add(cube.Bottom);
        }

        private static int Open(SeededRandom random, SymbolCube cube)
        {
            return random.Pick(Enumerable.Range(0, 4).Where(d => d == 0 ? cube.Row < _Size - 1 : d == 1 ? cube.Column < _Size - 1 : d == 2 ? cube.Row > 0 : cube.Column > 0).ToList());
        }

        private static string View(SymbolCube cube)
        {
            return cube.Top + "," + cube.North + "," + cube.East;
        }

        private static string Square(int column, int row)
        {
            return "ABCDE"[column] + CaseKit.I(row + 1);
        }
    }
}
