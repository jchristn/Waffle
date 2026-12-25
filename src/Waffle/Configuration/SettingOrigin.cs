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
        /// Text such as "default", "run", "step judging" or "dimension safety".
        /// </summary>
        /// <returns>Text.</returns>
        public override string ToString()
        {
            string scope = Scope == SettingScopeEnum.SubDimension ? "sub-dimension" : Scope.ToString().ToLowerInvariant();
            return String.IsNullOrEmpty(Name) ? scope : scope + " " + Name;
        }
    }
}
