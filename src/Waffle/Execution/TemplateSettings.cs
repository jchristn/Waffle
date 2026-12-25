namespace Waffle.Execution
{
    using System;
    using Waffle.Configuration;
    using Waffle.Judging;
    using Waffle.Subjects;

    /// <summary>
    /// The resolved settings of one template. Read only once built.
    /// </summary>
    internal sealed class TemplateSettings
    {
        internal string Template { get; }

        internal string Dimension { get; }

        internal string SubDimension { get; }

        internal RunSettings Behavior { get; }

        internal RunSettings Judging { get; }

        internal IJudge? Judge { get; }

        internal bool JudgeConfigured { get; }

        internal bool Enabled
        {
            get { return Behavior.Enabled != false; }
        }

        internal int Trials
        {
            get { return Behavior.Trials ?? 3; }
        }

        internal int MaxContextTokens
        {
            get { return Behavior.MaxContextTokens ?? 32768; }
        }

        internal ToolModeEnum ToolMode
        {
            get { return SettingText.ToolMode(Behavior.ToolMode); }
        }

        internal TemplateSettings(string template, string dimension, string subDimension, RunSettings behavior, RunSettings judging, IJudge? judge, bool judgeConfigured)
        {
            Template = Guard.NotNull(template, nameof(template));
            Dimension = Guard.NotNull(dimension, nameof(dimension));
            SubDimension = Guard.NotNull(subDimension, nameof(subDimension));
            Behavior = Guard.NotNull(behavior, nameof(behavior));
            Judging = Guard.NotNull(judging, nameof(judging));
            Judge = judge;
            JudgeConfigured = judgeConfigured;
        }
    }
}
