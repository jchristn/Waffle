namespace Waffle.Execution
{
    using System;
    using Waffle.Configuration;
    using Waffle.Subjects;

    /// <summary>
    /// Turns text settings into the types the run uses.
    /// </summary>
    internal static class SettingText
    {
        internal static ToolModeEnum ToolMode(string? value)
        {
            return value == null ? ToolModeEnum.Auto : Enum.Parse<ToolModeEnum>(value, true);
        }

        internal static StreamingModeEnum Streaming(string? value)
        {
            return value == null ? StreamingModeEnum.Off : Enum.Parse<StreamingModeEnum>(value, true);
        }

        internal static SamplingSettings Sampling(RunSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            return new SamplingSettings
            {
                Temperature = settings.Temperature,
                TopP = settings.TopP,
                MaxTokens = settings.MaxTokens,
                ReasoningEffort = settings.ReasoningEffort,
                Seed = settings.SamplingSeed
            };
        }
    }
}
