namespace Waffle.Generators.Code.Algorithm
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Hashing;

    /// <summary>
    /// Fewest rooms when a room is cleaned between two groups, but not between two meetings of the same group. Shortcuts:
    /// no cleaning at all, and cleaning after every meeting.
    /// </summary>
    public class RoomsFamily : IAlgorithmFamily
    {
        private static readonly int[] _Meetings = new int[] { 7, 9, 11, 13, 16 };

        private static readonly string[] _Groups = new string[] { "choir", "chess club", "board", "book circle", "drama group", "youth council" };

        /// <inheritdoc />
        public string Id
        {
            get { return "rooms"; }
        }

        /// <inheritdoc />
        public AlgorithmProblem Build(SeededRandom random, int level)
        {
            ArgumentNullException.ThrowIfNull(random);
            level = Math.Clamp(level, 1, 5);
            int clean = random.Range(3, 6) * 5;
            List<string> groups = random.Sample(_Groups, 3);
            List<int[]> meetings = new List<int[]>();
            int count = _Meetings[level - 1];
            for (int i = 0; i < count; i++)
            {
                int start = 9 * 60 + random.Range(0, 34 + 2 * count) * 5;
                meetings.Add(new int[] { start, start + random.Range(6, 18) * 5, random.Next(3) });
            }
            meetings = meetings.OrderBy(m => m[0]).ThenBy(m => m[1]).ToList();
            StringBuilder sb = new StringBuilder("These meetings take place on one day:\n\n");
            foreach (int[] m in meetings) sb.Append("- ").Append(Clock(m[0])).Append(" to ").Append(Clock(m[1])).Append(", ").Append(groups[m[2]]).Append('\n');
            sb.Append("\nEach meeting needs a room of its own for its whole time. Between two meetings that follow each other in the same room, the room is cleaned for ").Append(clean).Append(" minutes. Only when both are of the same group is there no cleaning, and the second may start at the minute the first ends. All rooms are alike and clean in the morning. How many rooms are needed at least?");
            return new AlgorithmProblem(sb.ToString(), "the number of rooms", Rooms(meetings, clean, 0), Rooms(meetings, 0, 0), Rooms(meetings, clean, clean));
        }

        // Every meeting that can follow another one in its room saves a room, so the fewest rooms are the meetings minus
        // the largest number of such pairs.
        private static string Rooms(List<int[]> meetings, int other, int same)
        {
            int[] before = new int[meetings.Count];
            Array.Fill(before, -1);
            int pairs = 0;
            for (int i = 0; i < meetings.Count; i++)
                if (Follow(meetings, other, same, i, before, new bool[meetings.Count])) pairs++;
            return CodeText.I(meetings.Count - pairs);
        }

        private static bool Follow(List<int[]> meetings, int other, int same, int first, int[] before, bool[] seen)
        {
            for (int next = 0; next < meetings.Count; next++)
            {
                if (seen[next] || meetings[next][0] < meetings[first][1] + (meetings[next][2] == meetings[first][2] ? same : other)) continue;
                seen[next] = true;
                if (before[next] >= 0 && !Follow(meetings, other, same, before[next], before, seen)) continue;
                before[next] = first;
                return true;
            }
            return false;
        }

        private static string Clock(int minutes)
        {
            return CodeText.I(minutes / 60).PadLeft(2, '0') + ":" + CodeText.I(minutes % 60).PadLeft(2, '0');
        }
    }
}
