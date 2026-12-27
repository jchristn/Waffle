namespace Waffle.Ranking
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// Scores of several models on the same cases, with the standard error of each difference from resamples that draw whole templates
    /// within each dimension. Every resample uses the same templates for all models, so the difference of two models is paired.
    /// Immutable once built.
    /// </summary>
    internal sealed class ClusterBootstrap
    {
        private readonly double[] _Scores;
        private readonly List<double[,]> _Covariances = new List<double[,]>();
        private readonly List<int> _Templates = new List<int>();

        /// <summary>
        /// Score of each model: the mean over the dimensions.
        /// </summary>
        internal IReadOnlyList<double> Scores
        {
            get { return _Scores; }
        }

        internal ClusterBootstrap(IReadOnlyList<ScoreStratum> strata, int models, int resamples, SeededRandom random)
        {
            Guard.NotNull(strata, nameof(strata));
            Guard.NotNull(random, nameof(random));
            models = Guard.AtLeastZero(models);
            resamples = Math.Max(1, resamples);
            _Scores = new double[models];
            double[] sums = new double[models];
            foreach (ScoreStratum stratum in strata)
            {
                int templates = stratum.Weights.Length;
                double total = stratum.Weights.Sum();
                double[] full = new double[models];
                for (int m = 0; m < models; m++)
                {
                    full[m] = stratum.Sums[m].Sum() / total;
                    _Scores[m] += full[m] / strata.Count;
                }
                double[,] covariance = new double[models, models];
                _Covariances.Add(covariance);
                _Templates.Add(templates);
                // One template says nothing about how others would do. How many are needed is a matter of eligibility.
                if (templates < 2) continue;
                for (int r = 0; r < resamples; r++)
                {
                    double weight = 0;
                    Array.Clear(sums);
                    for (int i = 0; i < templates; i++)
                    {
                        int drawn = random.Next(templates);
                        weight += stratum.Weights[drawn];
                        for (int m = 0; m < models; m++) sums[m] += stratum.Sums[m][drawn];
                    }
                    for (int m = 0; m < models; m++) sums[m] = sums[m] / weight - full[m];
                    for (int m = 0; m < models; m++)
                        for (int k = 0; k <= m; k++) covariance[m, k] += sums[m] * sums[k];
                }
                // Resamples of few templates are too alike. The factor makes their variance unbiased.
                double scale = templates / (templates - 1.0) / resamples / strata.Count / strata.Count;
                for (int m = 0; m < models; m++)
                    for (int k = 0; k <= m; k++) covariance[k, m] = covariance[m, k] = covariance[m, k] * scale;
            }
        }

        /// <summary>
        /// Standard error of the difference of two models.
        /// </summary>
        /// <param name="first">Index of a model.</param>
        /// <param name="second">Index of another model, or -1 for the score of the first alone.</param>
        /// <returns>Standard error, at least 0.</returns>
        internal double Error(int first, int second)
        {
            return Math.Sqrt(_Covariances.Sum(c => Variance(c, first, second)));
        }

        /// <summary>
        /// Degrees of freedom of the standard error, after Welch and Satterthwaite.
        /// </summary>
        /// <param name="first">Index of a model.</param>
        /// <param name="second">Index of another model, or -1 for the score of the first alone.</param>
        /// <returns>Degrees of freedom, at least 1.</returns>
        internal double Freedom(int first, int second)
        {
            double sum = 0;
            double squares = 0;
            for (int i = 0; i < _Covariances.Count; i++)
            {
                double variance = Variance(_Covariances[i], first, second);
                sum += variance;
                if (_Templates[i] > 1) squares += variance * variance / (_Templates[i] - 1);
            }
            return squares <= 0 ? 1 : Math.Max(1, sum * sum / squares);
        }

        /// <summary>
        /// Two-sided p-value for the hypothesis that two models score the same over all templates that could have been written.
        /// </summary>
        /// <param name="first">Index of a model.</param>
        /// <param name="second">Index of another model.</param>
        /// <returns>P-value, 0 to 1.</returns>
        internal double PValue(int first, int second)
        {
            double difference = Math.Abs(_Scores[first] - _Scores[second]);
            if (difference < 1e-12) return 1;
            double error = Error(first, second);
            // The same difference in every template leaves no spread to measure. Then the chance that all of them point one way counts.
            if (error < 1e-9) return Math.Min(1, Math.Pow(2, 1 - _Templates.Sum()));
            return StudentT.TwoSided(difference / error, Freedom(first, second));
        }

        private static double Variance(double[,] covariance, int first, int second)
        {
            if (second < 0) return covariance[first, first];
            return Math.Max(0, covariance[first, first] + covariance[second, second] - 2 * covariance[first, second]);
        }
    }
}
