namespace Waffle.Configuration
{
    using System;

    /// <summary>
    /// Where the effective value of a setting came from.
    /// </summary>
    public class SettingOrigin
    {
        private SettingScopeEnum _Scope = SettingScopeEnum.Default;

        /// <summary>
        /// Scope that supplied the value.
        /// </summary>
        public SettingScopeEnum Scope
        {
            get { return _Scope; }
            set { _Scope = Guard.Defined(value); }
        }

        /// <summary>
        /// Name within the scope, such as the dimension id. Null for Default and Run.
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// True when the value was given on the request or the command line. Such a value acts at the run scope but
        /// also replaces the profile's step values.
        /// </summary>
        public bool FromRequest { get; set; } = false;

        /// <summary>
        /// Position in the order of precedence: default, run, step, request, then the narrower scopes. A higher number
        /// wins.
        /// </summary>
        /// <returns>0 or more.</returns>
        public int Rank()
        {
            if (FromRequest) return 3;
            switch (Scope)
            {
                case SettingScopeEnum.Default: return 0;
                case SettingScopeEnum.Run: return 1;
                case SettingScopeEnum.Step: return 2;
                case SettingScopeEnum.Dimension:
                case SettingScopeEnum.Probe:
                case SettingScopeEnum.Pack: return 4;
                case SettingScopeEnum.SubDimension:
                case SettingScopeEnum.Task: return 5;
                default: return 6;
            }
        }

        /// <summary>
        /// Text such as "default", "run", "request", "step judging" or "dimension safety".
        /// </summary>
        /// <returns>Text.</returns>
        public override string ToString()
        {
            if (FromRequest) return "request";
            string scope = Scope == SettingScopeEnum.SubDimension ? "sub-dimension" : Scope.ToString().ToLowerInvariant();
            return String.IsNullOrEmpty(Name) ? scope : scope + " " + Name;
        }
    }
}
