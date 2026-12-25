namespace Waffle.Configuration
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    /// <summary>
    /// Built-in default values, parsed from the setting catalog so that the documented default is the one in effect.
    /// </summary>
    public static class BuiltInDefaults
    {
        /// <summary>
        /// The default of a setting in one step. Judging has no default for maxRetries and retryBaseDelayMs, because the
        /// judge's own options apply, and a task pack trial that runs out of time fails.
        /// </summary>
        /// <param name="descriptor">Setting. Not null.</param>
        /// <param name="step">Step.</param>
        /// <returns>A new value of the setting's type, or null when there is no default.</returns>
        public static object? Value(RunSettingDescriptor descriptor, RunStepEnum step)
        {
            ArgumentNullException.ThrowIfNull(descriptor);
            Guard.Defined(step, nameof(step));
            if (step == RunStepEnum.Judging && (descriptor.Name == "maxRetries" || descriptor.Name == "retryBaseDelayMs")) return null;
            if (step == RunStepEnum.Packs && descriptor.Name == "onTrialTimeout") return "fail";
            return Value(descriptor);
        }

        /// <summary>
        /// The default of a setting.
        /// </summary>
        /// <param name="descriptor">Setting. Not null.</param>
        /// <returns>A new value of the setting's type, or null when there is no default.</returns>
        public static object? Value(RunSettingDescriptor descriptor)
        {
            ArgumentNullException.ThrowIfNull(descriptor);
            string? text = descriptor.DefaultText;
            if (text == null) return null;
            switch (descriptor.Type)
            {
                case SettingValueTypeEnum.Integer: return Int32.Parse(text, CultureInfo.InvariantCulture);
                case SettingValueTypeEnum.Number: return Double.Parse(text, CultureInfo.InvariantCulture);
                case SettingValueTypeEnum.Boolean: return String.Equals(text, "true", StringComparison.Ordinal);
                case SettingValueTypeEnum.IntegerList: return text.Split(',').Select(p => Int32.Parse(p.Trim(), CultureInfo.InvariantCulture)).ToList();
                default: return text;
            }
        }
    }
}
