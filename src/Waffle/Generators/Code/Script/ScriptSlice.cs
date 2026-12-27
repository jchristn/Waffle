namespace Waffle.Generators.Code.Script
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Start, end and step of a slice, each maybe None.
    /// </summary>
    internal sealed class ScriptSlice
    {
        private readonly object? _Start;
        private readonly object? _End;
        private readonly object? _Step;

        internal ScriptSlice(object? start, object? end, object? step)
        {
            _Start = start;
            _End = end;
            _Step = step;
        }

        internal bool Simple
        {
            get { return _Step == null || (_Step is long s && s == 1); }
        }

        // The positions of the slice in something of this length, in order.
        internal List<int> Positions(int length)
        {
            long step = _Step == null ? 1 : ScriptValues.Whole(_Step, "a step");
            if (step == 0) throw new ScriptException("the step of a slice is 0");
            long start = Place(_Start, step > 0 ? 0 : length - 1, length, step);
            long end = Place(_End, step > 0 ? length : -1, length, step);
            List<int> ret = new List<int>();
            for (long i = start; step > 0 ? i < end : i > end; i += step)
            {
                ret.Add((int)i);
                if (Math.Abs(step) > length) break;
            }
            return ret;
        }

        // First position of a simple slice, for inserting there.
        internal int First(int length)
        {
            return (int)Place(_Start, 0, length, 1);
        }

        private static long Place(object? value, long none, int length, long step)
        {
            if (value == null) return none;
            long n = ScriptValues.Whole(value, "the limit of a slice");
            if (n < 0) n = n < -length ? -1 - (step > 0 ? -1 : 0) : n + length;
            if (step > 0) return Math.Clamp(n, 0, length);
            return Math.Clamp(n, -1, length - 1);
        }
    }
}
