namespace Waffle.Generators.Policy.Desk
{
    using System;
    using System.Text.Json.Nodes;

    /// <summary>
    /// One rule of one book in policy.precedence: a condition on a parcel, and the route or the packing that follows.
    /// </summary>
    internal class PrecedenceRule
    {
        /// <summary>
        /// Field of the record that the rule reads, or empty for a rule about all parcels.
        /// </summary>
        internal string Field { get; }

        /// <summary>
        /// Value of the field, or the number that it must be above.
        /// </summary>
        internal JsonNode? Value { get; }

        /// <summary>
        /// Which parcels, in words.
        /// </summary>
        internal string Who { get; }

        /// <summary>
        /// Route or packing.
        /// </summary>
        internal string Result { get; }

        internal PrecedenceRule(string field, JsonNode? value, string who, string result)
        {
            Field = field ?? throw new ArgumentNullException(nameof(field));
            Value = value;
            Who = who ?? throw new ArgumentNullException(nameof(who));
            Result = result ?? throw new ArgumentNullException(nameof(result));
        }

        /// <summary>
        /// Whether the rule is about this parcel.
        /// </summary>
        internal bool Fits(JsonObject parcel)
        {
            ArgumentNullException.ThrowIfNull(parcel);
            if (Field.Length < 1) return true;
            if (Value!.GetValueKind() == System.Text.Json.JsonValueKind.Number) return parcel[Field]!.GetValue<int>() > Value.GetValue<int>();
            return parcel[Field]!.GetValue<string>() == Value.GetValue<string>();
        }
    }
}
