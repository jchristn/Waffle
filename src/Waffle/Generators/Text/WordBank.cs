namespace Waffle.Generators.Text
{
    using System.Collections.Generic;

    /// <summary>
    /// Word lists the text-dimension generators draw from. Plain ASCII, no proper nouns that could collide with
    /// answers.
    /// </summary>
    public static class WordBank
    {
        /// <summary>
        /// First names.
        /// </summary>
        public static readonly IReadOnlyList<string> Names = new List<string>
        {
            "Ana", "Ben", "Cleo", "Dev", "Eli", "Fay", "Gus", "Hana", "Ivo", "Jun", "Kira", "Leo", "Mira", "Nico", "Omar", "Pia",
            "Quin", "Rosa", "Sami", "Tess", "Uma", "Vic", "Wes", "Yara", "Zane"
        };

        /// <summary>
        /// Place names for vaults, warehouses and rooms.
        /// </summary>
        public static readonly IReadOnlyList<string> Places = new List<string>
        {
            "north", "south", "east", "west", "harbor", "orchard", "granite", "willow", "copper", "maple", "summit", "river",
            "cedar", "falcon", "meadow", "quarry", "beacon", "lagoon", "timber", "glacier"
        };

        /// <summary>
        /// Colors.
        /// </summary>
        public static readonly IReadOnlyList<string> Colors = new List<string> { "red", "blue", "green", "yellow", "white" };

        /// <summary>
        /// Pets.
        /// </summary>
        public static readonly IReadOnlyList<string> Pets = new List<string> { "cat", "dog", "parrot", "rabbit", "turtle" };

        /// <summary>
        /// Drinks.
        /// </summary>
        public static readonly IReadOnlyList<string> Drinks = new List<string> { "tea", "coffee", "milk", "juice", "water" };

        /// <summary>
        /// Topics for short writing tasks.
        /// </summary>
        public static readonly IReadOnlyList<string> Topics = new List<string>
        {
            "why teams write down decisions", "how a library lends books", "why bridges have expansion joints",
            "how rain gauges work", "why bread dough needs to rest", "how a bicycle gear changes effort",
            "why ships have watertight compartments", "how a compost pile heats up", "why maps use a scale",
            "how a thermostat keeps a room warm", "why backups should be tested", "how bees find flowers"
        };
    }
}
