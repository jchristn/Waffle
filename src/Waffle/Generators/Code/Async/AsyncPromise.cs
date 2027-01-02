namespace Waffle.Generators.Code.Async
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A promise or future of the simulated loop: done or not, and what runs next when it is.
    /// </summary>
    internal sealed class AsyncPromise
    {
        internal bool Done { get; set; } = false;

        internal List<Action> Waiters { get; } = new List<Action>();
    }
}
