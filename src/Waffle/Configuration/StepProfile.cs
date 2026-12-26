namespace Waffle.Configuration
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Settings of one step and of the scopes inside it.
    /// </summary>
    public class StepProfile
    {
        private RunSettings _Settings = new RunSettings();
        private Dictionary<SettingScopeEnum, Dictionary<string, RunSettings>> _Scopes = new Dictionary<SettingScopeEnum, Dictionary<string, RunSettings>>();

        /// <summary>
        /// Settings for the whole step.
        /// Not null.
        /// </summary>
        public RunSettings Settings
        {
            get { return _Settings; }
            set { _Settings = Guard.NotNull(value); }
        }

        /// <summary>
        /// Settings by narrower scope, then by name. Which scopes apply depends on the step.
        /// Not null.
        /// </summary>
        public Dictionary<SettingScopeEnum, Dictionary<string, RunSettings>> Scopes
        {
            get { return _Scopes; }
            set { _Scopes = Guard.NotNull(value); }
        }

        /// <summary>
        /// Settings given for a named scope.
        /// </summary>
        /// <param name="scope">Scope.</param>
        /// <param name="name">Name, or null.</param>
        /// <returns>Settings, or null.</returns>
        public RunSettings? Find(SettingScopeEnum scope, string? name)
        {
            Guard.Defined(scope, nameof(scope));
            Dictionary<string, RunSettings>? named;
            RunSettings? settings;
            return name != null && Scopes.TryGetValue(scope, out named) && named != null && named.TryGetValue(name, out settings) ? settings : null;
        }

        /// <summary>
        /// Settings of a named scope, created when absent.
        /// </summary>
        /// <param name="scope">Scope.</param>
        /// <param name="name">Name. Not null.</param>
        /// <returns>Settings.</returns>
        public RunSettings For(SettingScopeEnum scope, string name)
        {
            Guard.Defined(scope, nameof(scope));
            Guard.NotBlank(name, nameof(name));
            Dictionary<string, RunSettings>? named;
            if (!Scopes.TryGetValue(scope, out named) || named == null) Scopes[scope] = named = new Dictionary<string, RunSettings>(StringComparer.Ordinal);
            RunSettings? settings;
            if (!named.TryGetValue(name, out settings) || settings == null) named[name] = settings = new RunSettings();
            return settings;
        }
    }
}
