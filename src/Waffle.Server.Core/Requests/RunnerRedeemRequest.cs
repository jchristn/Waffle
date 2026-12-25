namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;

    /// <summary>
    /// What a runner says about itself when it enrolls.
    /// </summary>
    public class RunnerRedeemRequest
    {
        private string? _Token = null;
        private string? _Name = null;
        private string? _ProtocolVersion = null;
        private string? _WaffleVersion = null;
        private string? _Platform = null;
        private string? _Architecture = null;
        private List<string>? _Labels = null;

        /// <summary>
        /// One-time token. Required.
        /// </summary>
        public string? Token
        {
            get { return _Token; }
            set { _Token = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Name the runner proposes. The name of the enrollment wins.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = Require.MaxLength(value, 128); }
        }

        /// <summary>
        /// Protocol version, <c>major.minor</c>. Required.
        /// </summary>
        public string? ProtocolVersion
        {
            get { return _ProtocolVersion; }
            set { _ProtocolVersion = Require.MaxLength(value, 16); }
        }

        /// <summary>
        /// Waffle version of the runner.
        /// </summary>
        public string? WaffleVersion
        {
            get { return _WaffleVersion; }
            set { _WaffleVersion = Require.MaxLength(value, 64); }
        }

        /// <summary>
        /// Operating system.
        /// </summary>
        public string? Platform
        {
            get { return _Platform; }
            set { _Platform = Require.MaxLength(value, 256); }
        }

        /// <summary>
        /// Processor architecture.
        /// </summary>
        public string? Architecture
        {
            get { return _Architecture; }
            set { _Architecture = Require.MaxLength(value, 32); }
        }

        /// <summary>
        /// Labels, at most 64. Used when the enrollment has none.
        /// </summary>
        public List<string>? Labels
        {
            get { return _Labels; }
            set { _Labels = Require.NoNulls(value); }
        }
    }
}
