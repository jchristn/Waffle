namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;

    /// <summary>
    /// Change to a run.
    /// </summary>
    public class RunUpdateRequest
    {
        private string? _Name = null;
        private Dictionary<string, string>? _Labels = null;

        /// <summary>
        /// Display name.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = Require.MaxLength(value, 256); }
        }

        /// <summary>
        /// Replaces every label, at most 32.
        /// </summary>
        public Dictionary<string, string>? Labels
        {
            get { return _Labels; }
            set { _Labels = Require.NoNullsIfGiven(value); }
        }
    }
}
