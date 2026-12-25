namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;

    /// <summary>
    /// Runner to enroll.
    /// </summary>
    public class RunnerEnrollmentRequest
    {
        private string? _Name = null;
        private List<string>? _Labels = null;
        private int? _ExpiresMinutes = null;

        /// <summary>
        /// Runner name. Required.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = Require.MaxLength(value, 128); }
        }

        /// <summary>
        /// Labels, at most 32.
        /// </summary>
        public List<string>? Labels
        {
            get { return _Labels; }
            set { _Labels = Require.NoNullsIfGiven(value); }
        }

        /// <summary>
        /// Lifetime of the token. Default 60. Minimum 1, maximum 1440.
        /// </summary>
        public int? ExpiresMinutes
        {
            get { return _ExpiresMinutes; }
            set { _ExpiresMinutes = Require.Range(value, 1, 1440); }
        }
    }
}
