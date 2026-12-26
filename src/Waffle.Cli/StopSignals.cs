namespace Waffle.Cli
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.InteropServices;
    using System.Threading;

    /// <summary>
    /// Lets a request of the system to end the process act like Ctrl+C: SIGTERM and, when the terminal was closed, SIGHUP. The
    /// first one asks the command to stop and write what it has. A second one ends the process. Dispose removes the handlers.
    /// </summary>
    public sealed class StopSignals : IDisposable
    {
        private readonly List<PosixSignalRegistration> _Registrations = new List<PosixSignalRegistration>();
        private readonly Func<bool> _Stop;
        private readonly ManualResetEventSlim _Ended = new ManualResetEventSlim(false);
        private int _Disposed = 0;

        /// <summary>
        /// Install the handlers.
        /// </summary>
        /// <param name="stop">Asks the command to stop. Returns false when it was asked before. Not null.</param>
        /// <exception cref="ArgumentNullException">stop is null.</exception>
        public StopSignals(Func<bool> stop)
        {
            ArgumentNullException.ThrowIfNull(stop);
            _Stop = stop;
            foreach (PosixSignal signal in new PosixSignal[] { PosixSignal.SIGTERM, PosixSignal.SIGHUP }) _Registrations.Add(PosixSignalRegistration.Create(signal, Handle));
        }

        /// <summary>
        /// Remove the handlers.
        /// </summary>
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _Disposed, 1) == 1) return;
            _Ended.Set();
            foreach (PosixSignalRegistration r in _Registrations) r.Dispose();
        }

        private void Handle(PosixSignalContext context)
        {
            if (!_Stop()) return;
            context.Cancel = true;
            // Windows ends the process when the handler of a closed console or a shutdown returns.
            if (OperatingSystem.IsWindows()) _Ended.Wait(TimeSpan.FromSeconds(20));
        }
    }
}
