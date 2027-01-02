namespace Waffle.Generators.Output.Data
{
    /// <summary>
    /// Kinds of values that JSON and YAML share.
    /// </summary>
    internal enum DataKindEnum
    {
        /// <summary>No value.</summary>
        Null,
        /// <summary>True or false.</summary>
        Boolean,
        /// <summary>A number.</summary>
        Number,
        /// <summary>Text.</summary>
        Text,
        /// <summary>A list of values.</summary>
        List,
        /// <summary>Keys with values.</summary>
        Object
    }
}
