namespace Waffle.Configuration
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Turns resolved settings into rows for plans and reports, and reads such rows back. Thread safe.
    /// </summary>
    public static class ResolvedSettingTable
    {
        /// <summary>
        /// Rows for a whole step.
        /// </summary>
        /// <param name="step">Step.</param>
        /// <param name="settings">Settings of the step. Not null.</param>
        /// <returns>One row for each setting the step uses.</returns>
        public static List<ResolvedSettingInfo> StepRows(RunStepEnum step, ResolvedSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            Guard.Defined(step, nameof(step));
            List<ResolvedSettingInfo> ret = new List<ResolvedSettingInfo>();
            foreach (RunSettingDescriptor d in RunSettingCatalog.All.Where(x => RunProfileResolver.Uses(x, step)))
                ret.Add(Row(step, null, d, settings, Text(BuiltInDefaults.Value(d, step))));
            return ret;
        }

        /// <summary>
        /// Rows for a narrower scope: the settings it gives, and any others that change because of them.
        /// </summary>
        /// <param name="step">Step.</param>
        /// <param name="scope">Scope. Not null.</param>
        /// <param name="wider">Settings of the next wider scope. Not null.</param>
        /// <param name="settings">Settings at the scope. Not null.</param>
        /// <returns>Rows, possibly none.</returns>
        public static List<ResolvedSettingInfo> ScopeRows(RunStepEnum step, SettingScopeRef scope, ResolvedSettings wider, ResolvedSettings settings)
        {
            ArgumentNullException.ThrowIfNull(scope);
            ArgumentNullException.ThrowIfNull(wider);
            ArgumentNullException.ThrowIfNull(settings);
            Guard.Defined(step, nameof(step));
            List<ResolvedSettingInfo> ret = new List<ResolvedSettingInfo>();
            foreach (RunSettingDescriptor d in RunSettingCatalog.All.Where(x => RunProfileResolver.Uses(x, step)))
            {
                string? before = Text(d.Get(wider.Values));
                SettingOrigin origin = settings.Origins[d.Name];
                bool given = origin.Scope == scope.Scope && String.Equals(origin.Name, scope.Name, StringComparison.Ordinal);
                if (given || !String.Equals(before, Text(d.Get(settings.Values)), StringComparison.Ordinal)) ret.Add(Row(step, scope, d, settings, before));
            }
            return ret;
        }

        /// <summary>
        /// The value in effect for a template, or for the whole step when the names are null.
        /// </summary>
        /// <param name="rows">Rows. Not null.</param>
        /// <param name="step">Step.</param>
        /// <param name="setting">Setting name. Not null.</param>
        /// <param name="dimension">Dimension, or null.</param>
        /// <param name="subDimension">Sub-dimension, or null.</param>
        /// <param name="template">Template, or null.</param>
        /// <returns>The row that applies, or null when the setting is not listed.</returns>
        public static ResolvedSettingInfo? Find(IEnumerable<ResolvedSettingInfo> rows, RunStepEnum step, string setting, string? dimension, string? subDimension, string? template)
        {
            rows = Guard.NoNulls(rows, nameof(rows));
            ArgumentNullException.ThrowIfNull(setting);
            Guard.Defined(step, nameof(step));
            string stepName = RunProfileResolver.StepName(step);
            List<ResolvedSettingInfo> candidates = rows.Where(r => r.Step == stepName && r.Setting == setting).ToList();
            return Match(candidates, SettingScopeEnum.Template, template) ?? Match(candidates, SettingScopeEnum.SubDimension, subDimension)
                ?? Match(candidates, SettingScopeEnum.Dimension, dimension) ?? candidates.FirstOrDefault(r => String.IsNullOrEmpty(r.Scope));
        }

        /// <summary>
        /// Name of a scope in rows and messages.
        /// </summary>
        /// <param name="scope">Scope.</param>
        /// <returns>Text such as dimension or sub-dimension.</returns>
        public static string ScopeName(SettingScopeEnum scope)
        {
            Guard.Defined(scope, nameof(scope));
            return new SettingOrigin { Scope = scope }.ToString();
        }

        private static ResolvedSettingInfo? Match(List<ResolvedSettingInfo> rows, SettingScopeEnum scope, string? name)
        {
            return name == null ? null : rows.FirstOrDefault(r => r.Scope == ScopeName(scope) && String.Equals(r.Name, name, StringComparison.Ordinal));
        }

        private static ResolvedSettingInfo Row(RunStepEnum step, SettingScopeRef? scope, RunSettingDescriptor d, ResolvedSettings settings, string? replaces)
        {
            return new ResolvedSettingInfo
            {
                Step = RunProfileResolver.StepName(step),
                Scope = scope == null ? null : ScopeName(scope.Scope),
                Name = scope?.Name,
                Setting = d.Name,
                Value = Text(d.Get(settings.Values)),
                Origin = settings.Origins[d.Name].ToString(),
                Replaces = replaces
            };
        }

        private static string? Text(object? value)
        {
            return value == null ? null : RunSettingDescriptor.Format(value);
        }
    }
}
