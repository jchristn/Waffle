namespace Waffle.Generators.Reasoning.Sufficiency
{
    using System;

    /// <summary>
    /// A true sentence of a puzzle. Numbers has the weight of each unknown in a linear fact and is empty otherwise; Fits
    /// tells whether an order of people fits the sentence.
    /// </summary>
    internal sealed class TwinFact
    {
        internal string Text { get; }

        internal int[] Numbers { get; }

        internal Func<int[], bool> Fits { get; }

        internal TwinFact(string text, int[] numbers)
        {
            Text = text;
            Numbers = numbers;
            Fits = o => true;
        }

        internal TwinFact(string text, Func<int[], bool> fits)
        {
            Text = text;
            Numbers = Array.Empty<int>();
            Fits = fits;
        }
    }
}
