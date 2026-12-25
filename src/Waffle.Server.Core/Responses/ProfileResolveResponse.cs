namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// Resolved settings.
    /// </summary>
    public class ProfileResolveResponse
    {
        private List<ResolvedSetting> _Settings = new List<ResolvedSetting>();

        /// <summary>
        /// Settings of every step, at most 1,000.
        /// </summary>
        public List<ResolvedSetting> Settings
        {
            get { return _Settings; }
            set { _Settings = Require.NoNulls(value); }
        }
    }
}
