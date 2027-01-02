namespace Waffle.Generators.Code.Async
{
    /// <summary>
    /// What a statement of an asynchronous program does.
    /// </summary>
    internal enum AsyncStepEnum
    {
        /// <summary>Prints a word.</summary>
        Print,

        /// <summary>Waits for a time.</summary>
        Sleep,

        /// <summary>Lets others run: await null in JavaScript, a sleep of 0 in Python.</summary>
        Yield,

        /// <summary>Calls a function and waits for it.</summary>
        Call,

        /// <summary>Starts a function without waiting.</summary>
        Start,

        /// <summary>Waits for a function that was started.</summary>
        Join,

        /// <summary>Starts several functions and waits for all.</summary>
        All,

        /// <summary>Prints a word from a timer. JavaScript only.</summary>
        Timer,

        /// <summary>Prints a word from a promise that is already fulfilled. JavaScript only.</summary>
        Then
    }
}
