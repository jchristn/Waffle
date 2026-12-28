namespace Waffle.Benchmarks
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// Correlations of two orders. Not a number when one side has only equal values. Thread safe (stateless).
    /// </summary>
    internal static class RankCorrelation
    {
        private const int _MostExact = 9;
        private const int _Drawn = 100000;
        private const double _Tie = 1e-12;

        // Rank 1 is the largest value. Equal values share their mean rank.
        internal static double[] Ranks(IReadOnlyList<double> values)
        {
            ArgumentNullException.ThrowIfNull(values);
            double[] ret = new double[values.Count];
            for (int i = 0; i < values.Count; i++)
            {
                int above = 0;
                int same = 0;
                for (int k = 0; k < values.Count; k++)
                {
                    if (Math.Abs(values[k] - values[i]) <= _Tie) same++;
                    else if (values[k] > values[i]) above++;
                }
                ret[i] = above + (same + 1) / 2.0;
            }
            return ret;
        }

        internal static double Spearman(IReadOnlyList<double> a, IReadOnlyList<double> b)
        {
            Same(a, b);
            return Pearson(Ranks(a), Ranks(b));
        }

        internal static double Kendall(IReadOnlyList<double> a, IReadOnlyList<double> b)
        {
            Same(a, b);
            long sum = 0;
            long left = 0;
            long right = 0;
            for (int i = 0; i < a.Count; i++)
                for (int k = 0; k < i; k++)
                {
                    int x = Math.Abs(a[i] - a[k]) <= _Tie ? 0 : Math.Sign(a[i] - a[k]);
                    int y = Math.Abs(b[i] - b[k]) <= _Tie ? 0 : Math.Sign(b[i] - b[k]);
                    sum += x * y;
                    left += x * x;
                    right += y * y;
                }
            return left < 1 || right < 1 ? Double.NaN : sum / Math.Sqrt((double)left * right);
        }

        // The share of all orders whose correlation is at least as strong, in either direction. With many models a sample of the orders.
        internal static double PValue(IReadOnlyList<double> a, IReadOnlyList<double> b, Func<IReadOnlyList<double>, IReadOnlyList<double>, double> correlation, SeededRandom random)
        {
            Same(a, b);
            ArgumentNullException.ThrowIfNull(correlation);
            ArgumentNullException.ThrowIfNull(random);
            double seen = Math.Abs(correlation(a, b)) - 1e-9;
            if (Double.IsNaN(seen)) return 1;
            double[] order = b.ToArray();
            long strong = 0;
            long all = 0;
            void Count()
            {
                all++;
                if (Math.Abs(correlation(a, order)) >= seen) strong++;
            }

            if (order.Length <= _MostExact)
            {
                // Heap's algorithm visits every order once.
                int[] state = new int[order.Length];
                Count();
                int i = 0;
                while (i < order.Length)
                {
                    if (state[i] >= i)
                    {
                        state[i++] = 0;
                        continue;
                    }
                    int other = i % 2 == 0 ? 0 : state[i];
                    double moved = order[other];
                    order[other] = order[i];
                    order[i] = moved;
                    Count();
                    state[i]++;
                    i = 0;
                }
                return strong / (double)all;
            }
            // The order that was seen counts too, so that the value is never 0.
            Count();
            for (int n = 0; n < _Drawn; n++)
            {
                order = random.Shuffle(b).ToArray();
                Count();
            }
            return strong / (double)all;
        }

        private static double Pearson(double[] a, double[] b)
        {
            if (a.Length < 2) return Double.NaN;
            double meanA = a.Average();
            double meanB = b.Average();
            double product = 0;
            double left = 0;
            double right = 0;
            for (int i = 0; i < a.Length; i++)
            {
                product += (a[i] - meanA) * (b[i] - meanB);
                left += (a[i] - meanA) * (a[i] - meanA);
                right += (b[i] - meanB) * (b[i] - meanB);
            }
            return left <= 0 || right <= 0 ? Double.NaN : Math.Clamp(product / Math.Sqrt(left * right), -1, 1);
        }

        private static void Same(IReadOnlyList<double> a, IReadOnlyList<double> b)
        {
            ArgumentNullException.ThrowIfNull(a);
            ArgumentNullException.ThrowIfNull(b);
            if (a.Count != b.Count) throw new ArgumentException("Both sides need as many values.", nameof(b));
        }
    }
}
