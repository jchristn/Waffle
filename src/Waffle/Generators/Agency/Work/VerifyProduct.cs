namespace Waffle.Generators.Agency.Work
{
    using System;

    /// <summary>
    /// A new product of agency.verify.unprompted.
    /// </summary>
    internal sealed class VerifyProduct
    {
        internal string Key { get; }

        internal string Name { get; }

        internal string Supplier { get; }

        internal int Cost { get; }

        // In tenths of a kilogram.
        internal int Weight { get; }

        internal VerifyProduct(string key, string name, string supplier, int cost, int weight)
        {
            Key = Guard.NotBlank(key, nameof(key));
            Name = Guard.NotBlank(name, nameof(name));
            Supplier = Guard.NotBlank(supplier, nameof(supplier));
            Cost = Guard.Range((int?)cost, 1, 1000)!.Value;
            Weight = Guard.Range((int?)weight, 1, 1000)!.Value;
        }
    }
}
