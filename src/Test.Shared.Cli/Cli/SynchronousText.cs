namespace Test.Shared.Cli
{
    using System;
    using System.IO;
    using System.Threading.Tasks;

    /// <summary>
    /// A text writer that keeps what is written and first runs an action, so that a test can act in the middle of a command.
    /// </summary>
    public sealed class SynchronousText : StringWriter
    {
        private readonly Func<Task> _Action;
        private bool _Busy = false;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="action">Runs before each write. Not null.</param>
        public SynchronousText(Func<Task> action)
        {
            ArgumentNullException.ThrowIfNull(action);
            _Action = action;
        }

        /// <inheritdoc />
        public override void Write(string? value)
        {
            Act();
            base.Write(value);
        }

        /// <inheritdoc />
        public override void WriteLine(string? value)
        {
            Act();
            base.WriteLine(value);
        }

        private void Act()
        {
            if (_Busy) return;
            _Busy = true;
            _Action().GetAwaiter().GetResult();
            _Busy = false;
        }
    }
}
