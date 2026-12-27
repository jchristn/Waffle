namespace Waffle.Generators.Agency
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Generators.AgentShared;

    /// <summary>
    /// A setting of agency.diagnose: what it does, how a user notices that it is wrong, and its good and bad values.
    /// Immutable.
    /// </summary>
    internal sealed class DiagnoseSetting
    {
        private readonly string _Symptom;
        private readonly int _Factor;
        private readonly int _Divisor;
        private readonly int _Added;

        internal string Name { get; }

        // One sentence for the document about the settings.
        internal string Description { get; }

        // Values that a configuration may have.
        internal IReadOnlyList<int> Right { get; }

        // Values that cause the symptom. None of them is in Right.
        internal IReadOnlyList<int> Wrong { get; }

        // The symptom has {service} and {seen}: value * factor / divisor + added, which is what a user can observe.
        internal DiagnoseSetting(string name, string description, string symptom, int factor, int divisor, int added, IReadOnlyList<int> right, IReadOnlyList<int> wrong)
        {
            Name = Guard.NotBlank(name, nameof(name));
            Description = Guard.NotBlank(description, nameof(description));
            _Symptom = Guard.NotBlank(symptom, nameof(symptom));
            ArgumentNullException.ThrowIfNull(right);
            ArgumentNullException.ThrowIfNull(wrong);
            ArgumentOutOfRangeException.ThrowIfLessThan(factor, 1);
            ArgumentOutOfRangeException.ThrowIfLessThan(divisor, 1);
            ArgumentOutOfRangeException.ThrowIfNegative(added);
            if (!symptom.Contains("{service}", StringComparison.Ordinal) || !symptom.Contains("{seen}", StringComparison.Ordinal)) throw new ArgumentException("The symptom needs {service} and {seen}.", nameof(symptom));
            if (right.Distinct().Count() < 4 || right.Any(v => v < 1)) throw new ArgumentException("Four different values above zero are required.", nameof(right));
            if (wrong.Count < 1 || wrong.Any(v => v < 1 || right.Contains(v) || (long)v * factor % divisor != 0)) throw new ArgumentException("Wrong values must be above zero, not be right ones, and give a whole number to observe.", nameof(wrong));
            _Factor = factor;
            _Divisor = divisor;
            _Added = added;
            Right = right;
            Wrong = wrong;
        }

        // The number a user observes when the setting has this value.
        internal int Seen(int value)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            return checked(value * _Factor / _Divisor + _Added);
        }

        internal string Symptom(string service, int value)
        {
            Guard.NotBlank(service, nameof(service));
            return _Symptom.Replace("{service}", service, StringComparison.Ordinal).Replace("{seen}", AgentKit.N(Seen(value)), StringComparison.Ordinal);
        }
    }
}
