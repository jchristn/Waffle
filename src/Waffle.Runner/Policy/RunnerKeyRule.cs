namespace Waffle.Runner.Policy
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// An environment variable that the server may refer to, and the hosts it may be sent to. Without the hosts, a server
    /// could have any key sent to an address of its choice.
    /// </summary>
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public class RunnerKeyRule
    {
        private string _Variable = "";
        private List<string> _Hosts = new List<string>();

        /// <summary>
        /// Environment variable name.
        /// Letters, digits and underscores; at most 256 characters.
        /// </summary>
        public string Variable
        {
            get { return _Variable; }
            set { _Variable = RunnerGuard.Variable(value); }
        }

        /// <summary>
        /// Host patterns, see RunnerHostPattern.
        /// At most 100. An empty list allows no host.
        /// </summary>
        public List<string> Hosts
        {
            get { return _Hosts; }
            set { _Hosts = RunnerHostPattern.CheckAll(value); }
        }
    }
}
