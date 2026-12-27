namespace Waffle.Generators.Context.Records
{
    using System.Collections.Generic;

    /// <summary>
    /// A trait that a question names in other words than the notes. The sentence has # for the person and @ for the word;
    /// only the words in Fits make the question true.
    /// </summary>
    internal sealed class MeaningTopic
    {
        internal MeaningTopic(string asked, string sentence, string[] fits, string[] others)
        {
            Asked = Guard.NotBlank(asked);
            Sentence = Guard.NotBlank(sentence);
            Fits = Guard.NotNull(fits);
            Others = Guard.NotNull(others);
        }

        internal static IReadOnlyList<MeaningTopic> All { get; } = new List<MeaningTopic>
        {
            new MeaningTopic("plays a string instrument", "# practices the @ every evening.", new string[] { "cello", "violin", "harp" }, new string[] { "trumpet", "flute", "clarinet", "trombone", "oboe", "tuba" }),
            new MeaningTopic("grew up in Portugal", "# spent the whole of childhood in @.", new string[] { "Lisbon", "Porto" }, new string[] { "Munich", "Naples", "Warsaw", "Dublin", "Helsinki", "Athens" }),
            new MeaningTopic("treats animals for a living", "# has worked as a @ for years.", new string[] { "veterinarian" }, new string[] { "dentist", "plumber", "librarian", "baker", "tailor", "locksmith" }),
            new MeaningTopic("keeps a pet with feathers", "# has a @ at home.", new string[] { "parrot", "canary", "budgie" }, new string[] { "tortoise", "hamster", "rabbit", "goldfish", "ferret", "poodle" }),
            new MeaningTopic("comes to work over water", "# takes the @ to the office.", new string[] { "ferry", "rowing boat" }, new string[] { "tram", "bicycle", "bus", "subway", "scooter", "train" }),
            new MeaningTopic("must stay away from bread made of wheat", "# has had @ since birth.", new string[] { "celiac disease" }, new string[] { "a nut allergy", "asthma", "a cat allergy", "hay fever", "a weak knee", "color blindness" }),
            new MeaningTopic("likes to look at planets at night", "# saved a long time for a new @.", new string[] { "telescope" }, new string[] { "microscope", "sewing machine", "surfboard", "coffee grinder", "tent", "lawn mower" })
        };

        // What the question asks for, after "the person who".
        internal string Asked { get; }

        internal string Sentence { get; }

        internal string[] Fits { get; }

        internal string[] Others { get; }
    }
}
