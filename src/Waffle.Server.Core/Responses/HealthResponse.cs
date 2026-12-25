namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// Health of the server.
    /// </summary>
    public class HealthResponse
    {
        private string _Status = "";
        private Dictionary<string, string> _Checks = new Dictionary<string, string>();

        /// <summary>
        /// <c>healthy</c>, <c>ready</c> or <c>notReady</c>.
        /// </summary>
        public string Status
        {
            get { return _Status; }
            set { _Status = value ?? ""; }
        }

        /// <summary>
        /// Check name to <c>ok</c> or a stable code.
        /// </summary>
        public Dictionary<string, string> Checks
        {
            get { return _Checks; }
            set { _Checks = Require.NoNulls(value); }
        }
    }
}
