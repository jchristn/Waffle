namespace Waffle.Workspaces
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Text;
    using Waffle.Telemetry;

    /// <summary>
    /// Counts the output of a command and notes when it arrived. Thread safe.
    /// </summary>
    internal sealed class OutputTimes
    {
        // Beyond this, later output is added to the last part of its stream.
        private const int _MaxParts = 1000;
        private readonly object _Lock = new object();
        private readonly long _Started = Stopwatch.GetTimestamp();
        private readonly List<OutputPart> _Parts = new List<OutputPart>();
        private readonly Dictionary<OutputStreamEnum, OutputPart> _Last = new Dictionary<OutputStreamEnum, OutputPart>();
        private long _Stdout = 0;
        private long _Stderr = 0;

        internal void Add(OutputStreamEnum stream, ReadOnlySpan<char> text)
        {
            Guard.Defined(stream, nameof(stream));
            int bytes = Encoding.UTF8.GetByteCount(text);
            lock (_Lock)
            {
                if (stream == OutputStreamEnum.Output) _Stdout += bytes;
                else _Stderr += bytes;
                OutputPart? last;
                if (_Parts.Count >= _MaxParts && _Last.TryGetValue(stream, out last))
                {
                    last.Bytes += bytes;
                    return;
                }
                OutputPart part = new OutputPart { OffsetMs = Stopwatch.GetElapsedTime(_Started).TotalMilliseconds, Stream = stream, Bytes = bytes };
                _Parts.Add(part);
                _Last[stream] = part;
            }
        }

        internal void Fill(WorkspaceCommandResult result)
        {
            ArgumentNullException.ThrowIfNull(result);
            lock (_Lock)
            {
                result.StandardOutputBytes = _Stdout;
                result.StandardErrorBytes = _Stderr;
                result.Output = new List<OutputPart>(_Parts);
            }
        }
    }
}
