namespace Waffle.Generators.Agency.Levels
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One service of the higher levels of agency.batch.
    /// </summary>
    internal sealed class FleetService
    {
        // The settings as they stand in its file.
        internal Dictionary<string, string> Values { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        internal string Name { get; }

        // The tier that holds for it, in its own file or in its profile.
        internal string Tier { get; set; } = "";

        internal string Path { get; set; } = "";

        internal List<FleetService> Needs { get; } = new List<FleetService>();

        internal FleetService(string name)
        {
            Name = Guard.NotBlank(name, nameof(name));
        }
    }
}
