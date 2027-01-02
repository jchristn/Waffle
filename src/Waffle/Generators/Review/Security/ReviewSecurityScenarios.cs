namespace Waffle.Generators.Review.Security
{
    using System.Collections.Generic;

    /// <summary>
    /// The tasks of the review.security tests: records of others, SQL from text, secrets in a log, a migration of a full
    /// database, and settings with unsafe defaults. Each is in Python and in TypeScript. Thread safe (immutable).
    /// </summary>
    public static class ReviewSecurityScenarios
    {
        private static readonly List<ReviewScenario> _All = new List<ReviewScenario>
        {
            OwnerScenario.Create(),
            ListingScenario.Create(),
            SignInScenario.Create(),
            MigrationScenario.Create(),
            SettingsScenario.Create()
        };

        /// <summary>
        /// Every scenario, in a fixed order. Treat them as read only.
        /// </summary>
        public static IReadOnlyList<ReviewScenario> All
        {
            get { return _All; }
        }
    }
}
