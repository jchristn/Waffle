namespace Waffle.Server.Core.Settings
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Settings: keys, sessions and sign-in.
    /// </summary>
    public class SecuritySettings
    {
        private string? _MasterKey = null;
        private string? _PreviousMasterKey = null;
        private int _PasswordIterations = 600000;
        private int _SessionHours = 24;
        private int _LoginMaxFailures = 10;
        private int _LoginLockoutMinutes = 15;
        private int _LoginMaxPerMinute = 60;
        private List<string> _AllowedEndpointHosts = new List<string>();

        /// <summary>
        /// Key that encrypts stored secrets, 32 to 1,024 characters. Empty uses the development key, which works only on this computer. Default empty.
        /// </summary>
        public string? MasterKey
        {
            get { return _MasterKey; }
            set { _MasterKey = SettingRules.Key(value, "security.masterKey"); }
        }

        /// <summary>
        /// Former master key, so that secrets encrypted with it can still be read. Default empty.
        /// </summary>
        public string? PreviousMasterKey
        {
            get { return _PreviousMasterKey; }
            set { _PreviousMasterKey = SettingRules.Key(value, "security.previousMasterKey"); }
        }

        /// <summary>
        /// PBKDF2 iterations of new password hashes. Minimum 100000, maximum 10000000. Default 600000.
        /// </summary>
        public int PasswordIterations
        {
            get { return _PasswordIterations; }
            set { _PasswordIterations = Require.Range(value, 100000, 10000000, "security.passwordIterations"); }
        }

        /// <summary>
        /// Lifetime of a session in hours. Minimum 1, maximum 720. Default 24.
        /// </summary>
        public int SessionHours
        {
            get { return _SessionHours; }
            set { _SessionHours = Require.Range(value, 1, 720, "security.sessionHours"); }
        }

        /// <summary>
        /// Failed sign-ins of one account before it has to wait. Minimum 1, maximum 1000. Default 10.
        /// </summary>
        public int LoginMaxFailures
        {
            get { return _LoginMaxFailures; }
            set { _LoginMaxFailures = Require.Range(value, 1, 1000, "security.loginMaxFailures"); }
        }

        /// <summary>
        /// Minutes an account waits, and the time over which failures count. Minimum 1, maximum 1440. Default 15.
        /// </summary>
        public int LoginLockoutMinutes
        {
            get { return _LoginLockoutMinutes; }
            set { _LoginLockoutMinutes = Require.Range(value, 1, 1440, "security.loginLockoutMinutes"); }
        }

        /// <summary>
        /// Sign-in attempts from one address in a minute. Minimum 1, maximum 100000. Default 60.
        /// </summary>
        public int LoginMaxPerMinute
        {
            get { return _LoginMaxPerMinute; }
            set { _LoginMaxPerMinute = Require.Range(value, 1, 100000, "security.loginMaxPerMinute"); }
        }

        /// <summary>
        /// Hosts that subjects may use. Empty allows every host except link-local and metadata addresses. <c>*.example.com</c> allows subdomains. Default empty.
        /// </summary>
        public List<string> AllowedEndpointHosts
        {
            get { return _AllowedEndpointHosts; }
            set { _AllowedEndpointHosts = Require.NoNulls(value, "security.allowedEndpointHosts") ?? new List<string>(); }
        }
    }
}
