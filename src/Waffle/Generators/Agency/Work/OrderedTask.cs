namespace Waffle.Generators.Agency.Work
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One task of agency.dependencies: its text, the tasks that come before it, and its result.
    /// </summary>
    internal sealed class OrderedTask
    {
        private string _Text = "";
        private int? _Result = null;

        internal const string Skipped = "skipped";

        internal string Name { get; }

        internal string Text
        {
            get { return _Text; }
            set { _Text = Guard.NotBlank(value); }
        }

        // Tasks whose results it uses or that it has to come after. Some of these are written in the other task only.
        internal HashSet<OrderedTask> First { get; } = new HashSet<OrderedTask>();

        // Null when the task is skipped.
        internal int? Result
        {
            get { return _Result; }
            set { _Result = Guard.AtLeastZero(value); }
        }

        internal OrderedTask(string name)
        {
            Name = Guard.NotBlank(name, nameof(name));
        }

        internal string Path
        {
            get { return "tasks/" + Name + ".md"; }
        }

        internal string Output
        {
            get { return "out/" + Name + ".txt"; }
        }

        // What the other tasks count it as.
        internal int Value
        {
            get { return Result ?? 0; }
        }
    }
}
