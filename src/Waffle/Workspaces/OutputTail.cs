namespace Waffle.Workspaces
{
    using System;
    using System.Text;

    /// <summary>
    /// Keeps the end of a stream of text within a limit. Thread safe, so output can be read after a timeout while the
    /// stream is still being drained.
    /// </summary>
    internal sealed class OutputTail
    {
        private readonly StringBuilder _Text = new StringBuilder();
        private readonly object _Lock = new object();
        private readonly int _Max;
        private bool _Truncated = false;

        internal bool Truncated
        {
            get { lock (_Lock) return _Truncated || _Text.Length > _Max; }
        }

        internal OutputTail(int max)
        {
            _Max = Math.Max(max, 1);
        }

        internal void Append(char[] buffer, int count)
        {
            ArgumentNullException.ThrowIfNull(buffer);
            lock (_Lock)
            {
                _Text.Append(buffer, 0, count);
                // Trim in large steps, so a long stream does not move the buffer for every read.
                if (_Text.Length <= (long)_Max * 2) return;
                _Text.Remove(0, _Text.Length - _Max);
                _Truncated = true;
            }
        }

        public override string ToString()
        {
            lock (_Lock)
            {
                if (_Text.Length <= _Max) return _Text.ToString();
                int start = _Text.Length - _Max;
                if (Char.IsLowSurrogate(_Text[start])) start++;
                return _Text.ToString(start, _Text.Length - start);
            }
        }
    }
}
