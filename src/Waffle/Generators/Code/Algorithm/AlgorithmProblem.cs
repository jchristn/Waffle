namespace Waffle.Generators.Code.Algorithm
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A problem of code.algorithm: the text, the only right answer, and the answers of shortcuts that miss the unusual
    /// rule. Thread safe (immutable).
    /// </summary>
    public class AlgorithmProblem
    {
        /// <summary>
        /// The problem without the line that says how to answer.
        /// </summary>
        public string Text { get; }

        /// <summary>
        /// What the answer line holds, for example "the total cost as a whole number".
        /// </summary>
        public string Asked { get; }

        /// <summary>
        /// Right answer.
        /// </summary>
        public string Answer { get; }

        /// <summary>
        /// Answers of shortcuts. A problem in which one of them equals the right answer is not used.
        /// </summary>
        public IReadOnlyList<string> Shortcuts { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="text">Problem. Not null.</param>
        /// <param name="asked">What the answer line holds. Not null.</param>
        /// <param name="answer">Right answer. Not null.</param>
        /// <param name="shortcuts">Answers of shortcuts, at least one. Not null.</param>
        /// <exception cref="ArgumentException">There is no shortcut.</exception>
        public AlgorithmProblem(string text, string asked, string answer, params string[] shortcuts)
        {
            ArgumentNullException.ThrowIfNull(text);
            ArgumentNullException.ThrowIfNull(asked);
            ArgumentNullException.ThrowIfNull(answer);
            Guard.NoNulls(shortcuts, nameof(shortcuts));
            if (shortcuts.Length < 1) throw new ArgumentException("At least one shortcut is needed.", nameof(shortcuts));
            Text = text;
            Asked = asked;
            Answer = answer;
            Shortcuts = shortcuts;
        }
    }
}
