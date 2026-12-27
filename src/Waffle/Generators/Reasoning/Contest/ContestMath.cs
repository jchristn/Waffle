namespace Waffle.Generators.Reasoning.Contest
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Exact arithmetic of the contest families.
    /// </summary>
    internal static class ContestMath
    {
        internal static long Gcd(long a, long b)
        {
            while (b != 0)
            {
                long t = a % b;
                a = b;
                b = t;
            }
            return Math.Abs(a);
        }

        internal static long Power(long value, long exponent, long modulus)
        {
            long ret = 1 % modulus;
            long b = value % modulus;
            for (long e = exponent; e > 0; e >>= 1)
            {
                if ((e & 1) == 1) ret = ret * b % modulus;
                b = b * b % modulus;
            }
            return ret;
        }

        internal static long Power(long value, int exponent)
        {
            long ret = 1;
            for (int i = 0; i < exponent; i++) ret = checked(ret * value);
            return ret;
        }

        internal static long Choose(long n, long k)
        {
            if (k < 0 || n < 0 || k > n) return 0;
            long ret = 1;
            for (long i = 1; i <= k; i++) ret = checked(ret * (n - k + i)) / i;
            return ret;
        }
    }
}
