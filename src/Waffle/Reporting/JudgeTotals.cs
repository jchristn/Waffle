namespace Waffle.Reporting
{
    /// <summary>
    /// Adds the use of a judge to that of the tested model. Thread safe (stateless).
    /// </summary>
    internal static class JudgeTotals
    {
        internal static long Tokens(long own, long? judgeInput, long? judgeOutput)
        {
            return Guard.Add(Guard.AtLeastZero(own), Guard.Add(Guard.AtLeastZero(judgeInput) ?? 0, Guard.AtLeastZero(judgeOutput) ?? 0));
        }

        // An unknown part makes the sum unknown. A judge that sent nothing cost nothing.
        internal static decimal? Cost(decimal? own, long judgeRequests, decimal? judge)
        {
            if (own == null || (judge == null && judgeRequests > 0)) return null;
            return Guard.Add(own.Value, Guard.AtLeastZero(judge) ?? 0);
        }
    }
}
