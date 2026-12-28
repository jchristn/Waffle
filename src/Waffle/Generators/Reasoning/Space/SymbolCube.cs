namespace Waffle.Generators.Reasoning.Space
{
    using System.Collections.Generic;

    /// <summary>
    /// A cube with a symbol on each side, and where it stands.
    /// </summary>
    internal sealed class SymbolCube
    {
        // Sides: top, bottom, north, east, south, west.
        private string[] _Sides;

        internal int Column { get; private set; }

        internal int Row { get; private set; }

        internal string Top
        {
            get { return _Sides[0]; }
        }

        internal string Bottom
        {
            get { return _Sides[1]; }
        }

        internal string North
        {
            get { return _Sides[2]; }
        }

        internal string East
        {
            get { return _Sides[3]; }
        }

        internal SymbolCube(IReadOnlyList<string> sides, int column, int row)
        {
            _Sides = new string[] { sides[0], sides[1], sides[2], sides[3], sides[4], sides[5] };
            Column = column;
            Row = row;
        }

        internal string Side(int side)
        {
            return _Sides[side];
        }

        // Tip the cube over its lower edge toward 0 north, 1 east, 2 south or 3 west.
        internal void Tip(int toward)
        {
            string[] s = _Sides;
            // The top comes to the side that it is tipped toward, that side to the bottom, and the bottom to the side behind.
            string[] next = new string[] { s[2 + (toward + 2) % 4], s[2 + toward], s[2], s[3], s[4], s[5] };
            next[2 + toward] = s[0];
            next[2 + (toward + 2) % 4] = s[1];
            _Sides = next;
            Column += toward == 1 ? 1 : toward == 3 ? -1 : 0;
            Row += toward == 0 ? 1 : toward == 2 ? -1 : 0;
        }

        // A quarter turn on the spot, seen from above.
        internal void Turn(bool clockwise)
        {
            string[] s = _Sides;
            _Sides = clockwise ? new string[] { s[0], s[1], s[5], s[2], s[3], s[4] } : new string[] { s[0], s[1], s[3], s[4], s[5], s[2] };
        }
    }
}
