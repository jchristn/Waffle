namespace Waffle.Runner.Agent
{
    using System;
    using System.Text.Json;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// What the runner keeps on disk about a lease. It never holds a key: literal keys of the offer are removed.
    /// </summary>
    public class RunnerRunFile
    {
        private string _RunnerId = "";
        private RunnerRunOffer _Offer = new RunnerRunOffer();
        private RunnerRunLimits _Limits = new RunnerRunLimits();
        private int _Attempt = 0;
        private int _EarlierAttempts = 0;

        /// <summary>
        /// Runner that accepted the run. Another enrollment does not touch it.
        /// 1 to 64 letters, digits, _ or -.
        /// </summary>
        public string RunnerId
        {
            get { return _RunnerId; }
            set { _RunnerId = RunnerGuard.Id(value); }
        }

        /// <summary>
        /// The offer without literal keys.
        /// Not null.
        /// </summary>
        public RunnerRunOffer Offer
        {
            get { return _Offer; }
            set { _Offer = RunnerGuard.NotNull(value); }
        }

        /// <summary>
        /// Whether literal keys were removed from the offer, so that a restart needs the offer again.
        /// Default false.
        /// </summary>
        public bool NeedsSecret { get; set; } = false;

        /// <summary>
        /// Limits.
        /// Not null.
        /// </summary>
        public RunnerRunLimits Limits
        {
            get { return _Limits; }
            set { _Limits = RunnerGuard.NotNull(value); }
        }

        /// <summary>
        /// Seed of the generated cases. Any value is valid.
        /// </summary>
        public int Seed { get; set; } = 0;

        /// <summary>
        /// Attempts started.
        /// Default 0, minimum 0.
        /// </summary>
        public int Attempt
        {
            get { return _Attempt; }
            set { _Attempt = RunnerGuard.Range(value, 0, 1000000); }
        }

        /// <summary>
        /// Whether the server wants the run to be paused.
        /// Default false.
        /// </summary>
        public bool Paused { get; set; } = false;

        /// <summary>
        /// Attempts of older leases that this one continues. They do not count toward the limit of restarts. Default 0, 0 to 1000000.
        /// </summary>
        public int EarlierAttempts
        {
            get { return _EarlierAttempts; }
            set { _EarlierAttempts = RunnerGuard.Range(value, 0, 1000000); }
        }

        /// <summary>
        /// Whether the run did all it had to do, so that nothing can continue. Default false.
        /// </summary>
        public bool Completed { get; set; } = false;

        /// <summary>
        /// Whether an offer holds a key that must not be written to disk.
        /// </summary>
        /// <param name="offer">Offer. Not null.</param>
        /// <returns>True when it does.</returns>
        /// <exception cref="ArgumentNullException">Offer is null.</exception>
        public static bool HasLiteralKey(RunnerRunOffer offer)
        {
            ArgumentNullException.ThrowIfNull(offer);
            return HasLiteralKey(offer.Subject) || offer.Judge != null && HasLiteralKey(offer.Judge.Subject);
        }

        /// <summary>
        /// Copy an offer without literal keys.
        /// </summary>
        /// <param name="offer">Offer. Not null.</param>
        /// <returns>The copy.</returns>
        /// <exception cref="ArgumentNullException">Offer is null.</exception>
        public static RunnerRunOffer WithoutKeys(RunnerRunOffer offer)
        {
            ArgumentNullException.ThrowIfNull(offer);
            RunnerRunOffer copy = (RunnerRunOffer)RunnerProtocol.Deserialize(RunnerProtocol.Serialize(offer));
            Clear(copy.Subject);
            if (copy.Judge != null) Clear(copy.Judge.Subject);
            return copy;
        }

        private static bool HasLiteralKey(RunnerSubject subject)
        {
            return subject.ApiKey != null || subject.Headers.Exists(h => h.Value != null);
        }

        private static void Clear(RunnerSubject subject)
        {
            subject.ApiKey = null;
            subject.Headers.RemoveAll(h => h.Value != null);
        }
    }
}
