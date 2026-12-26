namespace Waffle.Exceptions
{
    using System;

    /// <summary>
    /// Thrown when another run has a journal open. Nothing was read or changed.
    /// </summary>
    public class JournalInUseException : WaffleConfigurationException
    {
        /// <summary>
        /// Process that has the journal open, or null when it is not known. Minimum 1.
        /// </summary>
        public int? ProcessId { get; }

        /// <summary>
        /// Instantiate the exception.
        /// </summary>
        /// <param name="path">Path of the journal. Not blank.</param>
        /// <param name="processId">Process that has it open, or null when it is not known. Minimum 1.</param>
        /// <param name="inner">What opening it reported. Not null.</param>
        /// <exception cref="ArgumentException">path is blank.</exception>
        /// <exception cref="ArgumentNullException">inner is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">processId is below 1.</exception>
        public JournalInUseException(string path, int? processId, Exception inner)
            : base("The journal " + Guard.NotBlank(path, nameof(path)) + " is in use by " + (processId == null ? "another process" : "process " + processId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))
                + ", so its run is still active. Wait until that has ended, or stop it, before you continue the run.", Guard.NotNull(inner, nameof(inner)))
        {
            ProcessId = Guard.Range(processId, 1, Int32.MaxValue, nameof(processId));
        }
    }
}
