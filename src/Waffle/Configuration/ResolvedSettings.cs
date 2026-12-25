namespace Waffle.Configuration
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// The settings in effect at one place in a run, each with its origin.
    /// </summary>
    public class ResolvedSettings
    {
        private RunSettings _Values = new RunSettings();
        private Dictionary<string, SettingOrigin> _Origins = new Dictionary<string, SettingOrigin>(StringComparer.Ordinal);

        /// <summary>
        /// Values. A null value means no value applies, so the provider or subject decides.
        /// Not null.
        /// </summary>
        public RunSettings Values
        {
            get { return _Values; }
            set { _Values = Guard.NotNull(value); }
        }

        /// <summary>
        /// Origin by setting name, for every setting the step uses.
        /// Not null.
        /// </summary>
        public Dictionary<string, SettingOrigin> Origins
        {
            get { return _Origins; }
            set { _Origins = Guard.NotNull(value); }
        }

        /// <summary>
        /// Text such as "trials = 10 (dimension safety)".
        /// </summary>
        /// <param name="name">Setting name.</param>
        /// <returns>Text; "name is not a setting" for an unknown name.</returns>
        public string Describe(string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            RunSettingDescriptor? d = RunSettingCatalog.Find(name);
            if (d == null) return name + " is not a setting";
            object? value = d.Get(Values);
            SettingOrigin? origin;
            string from = Origins.TryGetValue(name, out origin) ? origin.ToString() : "default";
            return name + " = " + (value == null ? "not set" : RunSettingDescriptor.Format(value)) + " (" + from + ")";
        }
    }
}
