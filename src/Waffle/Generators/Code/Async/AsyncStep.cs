namespace Waffle.Generators.Code.Async
{
    using System.Collections.Generic;

    /// <summary>
    /// A statement of an asynchronous program.
    /// </summary>
    internal sealed class AsyncStep
    {
        internal AsyncStepEnum Kind { get; }

        /// <summary>
        /// Word to print, or null.
        /// </summary>
        internal string? Word { get; }

        /// <summary>
        /// Milliseconds to wait.
        /// </summary>
        internal int Delay { get; }

        /// <summary>
        /// Numbers of the functions it calls, starts or waits for.
        /// </summary>
        internal List<int> Functions { get; }

        internal AsyncStep(AsyncStepEnum kind, string? word = null, int delay = 0, params int[] functions)
        {
            Kind = kind;
            Word = word;
            Delay = delay;
            Functions = new List<int>(functions);
        }
    }
}
