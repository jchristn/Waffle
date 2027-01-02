namespace Waffle.Subjects.Api
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Collects the arrival times of stream parts and writes them to an exchange.
    /// </summary>
    internal sealed class StreamClock
    {
        private readonly List<StreamPart> _Parts = new List<StreamPart>();

        internal void Add(double offsetMs, StreamPartEnum kind, int characters)
        {
            if (kind != StreamPartEnum.None) _Parts.Add(new StreamPart { OffsetMs = offsetMs, Kind = kind, Characters = characters });
        }

        // For a response that turned out not to be streamed.
        internal void Clear()
        {
            _Parts.Clear();
        }

        internal bool Any
        {
            get { return _Parts.Count > 0; }
        }

        internal void Fill(SubjectExchange e, bool capture)
        {
            ArgumentNullException.ThrowIfNull(e);
            e.OutputParts = _Parts.Count;
            if (capture) e.Parts = _Parts;
            if (_Parts.Count < 1) return;
            e.FirstReasoningMs = First(StreamPartEnum.Reasoning);
            e.FirstTextMs = First(StreamPartEnum.Text);
            e.FirstToolCallMs = First(StreamPartEnum.ToolCall);
            e.FirstOutputMs = _Parts[0].OffsetMs;
            e.LastOutputMs = _Parts[_Parts.Count - 1].OffsetMs;
            if (_Parts.Count < 2) return;
            List<double> gaps = new List<double>(_Parts.Count - 1);
            for (int i = 1; i < _Parts.Count; i++) gaps.Add(_Parts[i].OffsetMs - _Parts[i - 1].OffsetMs);
            gaps.Sort();
            int middle = gaps.Count / 2;
            e.GapMedianMs = gaps.Count % 2 == 1 ? gaps[middle] : (gaps[middle - 1] + gaps[middle]) / 2;
            e.GapP95Ms = gaps[(int)Math.Ceiling(gaps.Count * 0.95) - 1];
            e.GapMaxMs = gaps[gaps.Count - 1];
        }

        private double? First(StreamPartEnum kind)
        {
            return _Parts.FirstOrDefault(p => p.Kind == kind)?.OffsetMs;
        }
    }
}
