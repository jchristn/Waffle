namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;

    /// <summary>
    /// Change to a run.
    /// </summary>
    public class RunUpdateRequest
    {
        private string? _Name = null;
        private string? _Hardware = null;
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
        /// What the model ran on, such as <c>NVIDIA GB10</c>. An empty string removes it.
        /// </summary>
        public string? Hardware
        {
            get { return _Hardware; }
            set { _Hardware = Require.MaxLength(value, 128); }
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
