namespace Waffle.Generators.Reasoning.Zebra
{
    using System.Collections.Generic;

    /// <summary>
    /// A kind of value in a house puzzle, with the words for a person who has one.
    /// </summary>
    internal sealed class ZebraCategory
    {
        /// <summary>
        /// The categories in the order in which puzzles add them. No word is used twice.
        /// </summary>
        internal static readonly IReadOnlyList<ZebraCategory> All = new List<ZebraCategory>
        {
            new ZebraCategory("name", "a different name", "#", "Ana", "Boris", "Chidi", "Dalia", "Emil", "Farah", "Goran", "Hana"),
            new ZebraCategory("pet", "a different pet", "the person with the #", "cat", "parrot", "rabbit", "turtle", "ferret", "gecko", "hamster", "pony"),
            new ZebraCategory("drink", "a different favorite drink", "the person who drinks #", "tea", "cocoa", "milk", "cider", "lemonade", "espresso", "water", "kefir"),
            new ZebraCategory("job", "a different job", "the #", "baker", "nurse", "pilot", "tailor", "welder", "lawyer", "farmer", "potter"),
            new ZebraCategory("hobby", "a different hobby", "the person who enjoys #", "chess", "rowing", "knitting", "archery", "origami", "karate", "juggling", "fencing"),
            new ZebraCategory("car", "a car of a different color", "the owner of the # car", "red", "green", "white", "black", "silver", "purple", "yellow", "blue")
        };

        internal string Name { get; }

        internal string Has { get; }

        internal string Person { get; }

        internal IReadOnlyList<string> Words { get; }

        private ZebraCategory(string name, string has, string person, params string[] words)
        {
            Name = name;
            Has = has;
            Person = person;
            Words = words;
        }
    }
}
