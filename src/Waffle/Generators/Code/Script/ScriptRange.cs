namespace Waffle.Generators.Code.Script
{
    /// <summary>
    /// A range that is not written out.
    /// </summary>
    internal sealed class ScriptRange
    {
        internal long Start { get; }

        internal long Step { get; }

        internal long Count { get; }

        internal ScriptRange(long start, long end, long step)
        {
            if (step == 0) throw new ScriptException("the step of a range is 0");
            if (start < -ScriptValues.MaxNumber || start > ScriptValues.MaxNumber || end < -ScriptValues.MaxNumber || end > ScriptValues.MaxNumber || step < -ScriptValues.MaxNumber || step > ScriptValues.MaxNumber) throw new ScriptException("a range is too large");
            Start = start;
            Step = step;
            Count = step > 0 ? (end > start ? (end - start - 1) / step + 1 : 0) : (end < start ? (start - end - 1) / -step + 1 : 0);
        }
    }
}
