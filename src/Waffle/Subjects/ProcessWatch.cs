namespace Waffle.Subjects
{
    using System;
    using System.ComponentModel;
    using System.Diagnostics;

    /// <summary>
    /// Follows a started process: tells an observer, and on disposal makes sure that the process does not outlive its call.
    /// </summary>
    internal sealed class ProcessWatch : IDisposable
    {
        private readonly Process _Process;
        private readonly int _Id;
        private readonly IProcessObserver? _Observer;

        internal ProcessWatch(Process process, IProcessObserver? observer)
        {
            _Process = Guard.NotNull(process, nameof(process));
            _Id = process.Id;
            _Observer = observer;
            _Observer?.Started(process);
        }

        public void Dispose()
        {
            try
            {
                if (!_Process.HasExited) _Process.Kill(true);
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is Win32Exception || ex is NotSupportedException || ex is AggregateException)
            {
                // Already gone or not killable; nothing more to do.
            }
            _Observer?.Ended(_Id);
        }
    }
}
