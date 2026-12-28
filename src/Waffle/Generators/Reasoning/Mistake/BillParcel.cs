namespace Waffle.Generators.Reasoning.Mistake
{
    /// <summary>
    /// A parcel on the list of a bill.
    /// </summary>
    internal sealed class BillParcel
    {
        internal string Sender { get; }

        internal int Weight { get; }

        internal bool Abroad { get; }

        internal bool Express { get; }

        internal bool Fragile { get; }

        internal BillParcel(string sender, int weight, bool abroad, bool express, bool fragile)
        {
            Sender = Guard.NotBlank(sender);
            Weight = Guard.AtLeastZero(weight);
            Abroad = abroad;
            Express = express;
            Fragile = fragile;
        }
    }
}
