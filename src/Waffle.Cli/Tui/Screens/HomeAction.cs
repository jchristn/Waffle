namespace Waffle.Cli.Tui.Screens
{
    using System;

    /// <summary>
    /// One entry of the Home screen's action list.
    /// </summary>
    public class HomeAction
    {
        /// <summary>
        /// Text shown in the list.
        /// </summary>
        public string Label { get; }

        /// <summary>
        /// What the entry does.
        /// </summary>
        public Action Run { get; }

        /// <summary>
        /// Instantiate an action.
        /// </summary>
        /// <param name="label">Label. Not null.</param>
        /// <param name="run">Action. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public HomeAction(string label, Action run)
        {
            ArgumentNullException.ThrowIfNull(label);
            ArgumentNullException.ThrowIfNull(run);
            Label = label;
            Run = run;
        }
    }
}
