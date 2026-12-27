namespace Waffle.Ranking
{
    using System;

    /// <summary>
    /// How large a difference has to be to be found. Thread safe (stateless).
    /// </summary>
    public static class RankingPower
    {
        /// <summary>
        /// The smallest true difference that a two-sided test finds with a given power.
        /// </summary>
        /// <param name="error">Standard error of the difference. Below 0 counts as 0.</param>
        /// <param name="freedom">Degrees of freedom of the standard error. Any value is valid. Below 1 counts as 1.</param>
        /// <param name="alpha">Level of the test, 0.000000000001 to 1.</param>
        /// <param name="power">Chance to find the difference, 0.5 to 0.999.</param>
        /// <returns>Difference in the unit of the error.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Level or power is out of range.</exception>
        public static double SmallestDifference(double error, double freedom, double alpha, double power)
        {
            Guard.Range(alpha, 1e-12, 1);
            Guard.Range(power, 0.5, 0.999);
            return (StudentT.Critical(alpha, freedom) + StudentT.Critical(2 * (1 - power), freedom)) * Guard.AtLeastZero(error);
        }
    }
}
