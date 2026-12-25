namespace Waffle.Subjects
{
    using System.Diagnostics;

    /// <summary>
    /// Learns about the processes that ProcessRunner starts. Implementations must be thread safe and must not throw.
    /// </summary>
    public interface IProcessObserver
    {
        /// <summary>
        /// A process was started.
        /// </summary>
        /// <param name="process">Process. Not null. Do not keep or dispose it.</param>
        void Started(Process process);

        /// <summary>
        /// A process ended or was stopped.
        /// </summary>
        /// <param name="processId">Id of the process.</param>
        void Ended(int processId);
    }
}
