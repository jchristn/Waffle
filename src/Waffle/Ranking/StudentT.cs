namespace Waffle.Ranking
{
    using System;

    /// <summary>
    /// The t distribution of Student, which allows for a standard error that was estimated from few templates. Thread safe (stateless).
    /// </summary>
    public static class StudentT
    {
        private const double _Tiny = 1e-300;

        /// <summary>
        /// Probability of a value at least as far from zero as <paramref name="t"/>, in either direction.
        /// </summary>
        /// <param name="t">Value. Any value is valid. Not a number counts as zero.</param>
        /// <param name="freedom">Degrees of freedom. Below 1 counts as 1.</param>
        /// <returns>Probability, 0 to 1.</returns>
        public static double TwoSided(double t, double freedom)
        {
            if (Double.IsNaN(t)) return 1;
            if (Double.IsInfinity(t)) return 0;
            double v = Double.IsNaN(freedom) ? 1 : Math.Clamp(freedom, 1, 1e7);
            return Math.Clamp(Beta(v / (v + t * t), v / 2, 0.5), 0, 1);
        }

        /// <summary>
        /// The value that a share of the distribution is further from zero than, in either direction.
        /// </summary>
        /// <param name="probability">Two-sided probability. Values outside 1e-12 to 1 are clamped.</param>
        /// <param name="freedom">Degrees of freedom. Any value is valid. Below 1 counts as 1.</param>
        /// <returns>Value, at least 0.</returns>
        public static double Critical(double probability, double freedom)
        {
            double wanted = Double.IsNaN(probability) ? 1 : Math.Clamp(probability, 1e-12, 1);
            double low = 0;
            double high = 1;
            while (TwoSided(high, freedom) > wanted && high < 1e13) high *= 2;
            for (int i = 0; i < 200 && high - low > 1e-12 * high; i++)
            {
                double middle = (low + high) / 2;
                if (TwoSided(middle, freedom) > wanted) low = middle;
                else high = middle;
            }
            return wanted >= 1 ? 0 : (low + high) / 2;
        }

        // The regularized incomplete beta function, by its continued fraction.
        private static double Beta(double x, double a, double b)
        {
            if (x <= 0) return 0;
            if (x >= 1) return 1;
            double front = Math.Exp(LogGamma(a + b) - LogGamma(a) - LogGamma(b) + a * Math.Log(x) + b * Math.Log(1 - x));
            return x < (a + 1) / (a + b + 2) ? front * Fraction(x, a, b) / a : 1 - front * Fraction(1 - x, b, a) / b;
        }

        private static double Fraction(double x, double a, double b)
        {
            double c = 1;
            double d = 1 / NotZero(1 - (a + b) * x / (a + 1));
            double ret = d;
            for (int m = 1; m <= 10000; m++)
            {
                double even = m * (b - m) * x / ((a + 2 * m - 1) * (a + 2 * m));
                d = 1 / NotZero(1 + even * d);
                c = NotZero(1 + even / c);
                ret *= d * c;
                double odd = -(a + m) * (a + b + m) * x / ((a + 2 * m) * (a + 2 * m + 1));
                d = 1 / NotZero(1 + odd * d);
                c = NotZero(1 + odd / c);
                double step = d * c;
                ret *= step;
                if (Math.Abs(step - 1) < 1e-15) break;
            }
            return ret;
        }

        private static double NotZero(double value)
        {
            return Math.Abs(value) < _Tiny ? _Tiny : value;
        }

        // Lanczos approximation, accurate to about 15 digits for positive values.
        private static double LogGamma(double x)
        {
            double[] c = new double[] { 0.99999999999980993, 676.5203681218851, -1259.1392167224028, 771.32342877765313, -176.61502916214059, 12.507343278686905, -0.13857109526572012, 9.9843695780195716e-6, 1.5056327351493116e-7 };
            double sum = c[0];
            for (int i = 1; i < c.Length; i++) sum += c[i] / (x + i - 1);
            double t = x + 6.5;
            return 0.5 * Math.Log(2 * Math.PI) + (x - 0.5) * Math.Log(t) - t + Math.Log(sum);
        }
    }
}
