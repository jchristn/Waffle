namespace Waffle.Runner.Protocol
{
    using System;

    /// <summary>
    /// The parts of one large record that have arrived. Not thread safe.
    /// </summary>
    internal sealed class RunnerRecordParts
    {
        // An empty place costs a reference, which is as much memory as four characters.
        private const int _PlaceChars = 4;
        private readonly string?[] _Texts;
        private int _Missing;
        private long _Size;

        /// <summary>
        /// Number of parts of the whole record.
        /// </summary>
        internal int Count
        {
            get { return _Texts.Length; }
        }

        /// <summary>
        /// Whether every part is here.
        /// </summary>
        internal bool IsComplete
        {
            get { return _Missing < 1; }
        }

        /// <summary>
        /// Memory in use, in characters.
        /// </summary>
        internal long Size
        {
            get { return _Size; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="count">Number of parts, 1 to 100000.</param>
        internal RunnerRecordParts(int count)
        {
            _Texts = new string?[RunnerGuard.Range(count, 1, 100000, nameof(count))];
            _Missing = count;
            _Size = SizeFor(count);
        }

        /// <summary>
        /// Memory that the places for some parts take.
        /// </summary>
        /// <param name="count">Number of parts, 1 to 100000.</param>
        /// <returns>Characters.</returns>
        internal static long SizeFor(int count)
        {
            return (long)RunnerGuard.Range(count, 1, 100000, nameof(count)) * _PlaceChars;
        }

        /// <summary>
        /// Put a part in its place. One that is there is replaced.
        /// </summary>
        /// <param name="index">Place, from 0.</param>
        /// <param name="text">Text. Not null.</param>
        internal void Set(int index, string text)
        {
            RunnerGuard.Range(index, 0, _Texts.Length - 1, nameof(index));
            ArgumentNullException.ThrowIfNull(text);
            string? old = _Texts[index];
            if (old == null) _Missing--;
            _Size += text.Length - (old?.Length ?? 0);
            _Texts[index] = text;
        }

        /// <summary>
        /// Join the parts.
        /// </summary>
        /// <returns>Text.</returns>
        internal string Join()
        {
            return String.Concat(_Texts);
        }
    }
}
