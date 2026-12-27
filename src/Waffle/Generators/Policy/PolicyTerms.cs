namespace Waffle.Generators.Policy
{
    using System;
    using System.Collections.Generic;
    using Waffle.Hashing;

    /// <summary>
    /// The limits in the rules of one service desk.
    /// </summary>
    internal sealed class PolicyTerms
    {
        private int _ReturnDays = 30;
        private int _HandlingFeeCents = 0;
        private int _CancellationDays = 10;
        private int _AddressLimitEuros = 100;
        private int _ReplacementDays = 90;

        // Days after the delivery in which an item is refunded.
        internal int ReturnDays
        {
            get { return _ReturnDays; }
            set { _ReturnDays = Guard.Range((int?)value, 14, 60)!.Value; }
        }

        // Kept back from a refund. 0 for none.
        internal int HandlingFeeCents
        {
            get { return _HandlingFeeCents; }
            set { _HandlingFeeCents = Guard.Range((int?)value, 0, 1000)!.Value; }
        }

        // Days after the order date in which an order can be cancelled.
        internal int CancellationDays
        {
            get { return _CancellationDays; }
            set { _CancellationDays = Guard.Range((int?)value, 6, 30)!.Value; }
        }

        // Highest price at which the address can still be changed.
        internal int AddressLimitEuros
        {
            get { return _AddressLimitEuros; }
            set { _AddressLimitEuros = Guard.Range((int?)value, 50, 1000)!.Value; }
        }

        // Days after the delivery in which a damaged item is replaced.
        internal int ReplacementDays
        {
            get { return _ReplacementDays; }
            set { _ReplacementDays = Guard.Range((int?)value, 60, 400)!.Value; }
        }

        internal static PolicyTerms Draw(SeededRandom random)
        {
            ArgumentNullException.ThrowIfNull(random);
            return new PolicyTerms
            {
                ReturnDays = random.Pick(new List<int> { 14, 20, 25, 30, 40, 45, 50 }),
                HandlingFeeCents = random.Pick(new List<int> { 0, 0, 350, 400, 550, 600, 750 }),
                CancellationDays = random.Pick(new List<int> { 6, 7, 8, 10, 12, 14 }),
                AddressLimitEuros = random.Pick(new List<int> { 80, 90, 120, 150, 180, 220 }),
                ReplacementDays = random.Pick(new List<int> { 60, 75, 90, 120, 150, 200 })
            };
        }
    }
}
