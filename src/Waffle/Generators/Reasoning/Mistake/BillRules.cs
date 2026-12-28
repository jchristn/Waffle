namespace Waffle.Generators.Reasoning.Mistake
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using Waffle.Hashing;

    /// <summary>
    /// The price rules of a bill for parcels, and the slips that people make with them.
    /// </summary>
    internal sealed class BillRules
    {
        /// <summary>
        /// Number of slips that Price knows.
        /// </summary>
        internal const int Slips = 7;

        internal int Light { get; }

        internal int Heavy { get; }

        private readonly int[] _Base;
        private readonly int _Abroad;
        private readonly int _Fragile;
        private readonly int _Less;
        private readonly int _Most;
        private readonly bool _Hard;

        // The last two rules hold from level 3 on.
        internal BillRules(SeededRandom random, bool hard)
        {
            ArgumentNullException.ThrowIfNull(random);
            Light = random.Range(4, 7);
            Heavy = Light + random.Range(5, 9);
            int low = random.Range(3, 6);
            int middle = low + random.Range(2, 4);
            _Base = new int[] { low, middle, middle + random.Range(3, 6) };
            _Abroad = random.Range(4, 8);
            _Fragile = random.Range(2, 3);
            _Less = random.Range(1, 2);
            _Most = 2 * (_Base[2] + _Abroad) - random.Range(1, 5);
            _Hard = hard;
        }

        internal string Text
        {
            get
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("1. A parcel of up to ").Append(Light).Append(" kg costs ").Append(_Base[0]).Append(" coins, one of more than ").Append(Light).Append(" kg and up to ").Append(Heavy).Append(" kg costs ").Append(_Base[1]).Append(" coins, and a heavier one costs ").Append(_Base[2]).Append(" coins.\n");
                sb.Append("2. A parcel that goes abroad costs ").Append(_Abroad).Append(" coins more.\n");
                sb.Append("3. For an express parcel, the price after rules 1 and 2 is doubled.\n");
                sb.Append("4. After that, a fragile parcel costs ").Append(_Fragile).Append(" coins more, unless it weighs up to ").Append(Light).Append(" kg.");
                if (_Hard)
                {
                    sb.Append("\n5. After that, the third parcel of the same sender on the list and every later one of that sender cost ").Append(_Less).Append(_Less == 1 ? " coin" : " coins").Append(" less each.");
                    sb.Append("\n6. At the end, a price above ").Append(_Most).Append(" coins is lowered to ").Append(_Most).Append(" coins.");
                }
                return sb.ToString();
            }
        }

        // The price of a parcel that is the nth of its sender. Slip 0 is the right price; the others change one rule.
        internal int Price(BillParcel parcel, int nth, int slip)
        {
            ArgumentNullException.ThrowIfNull(parcel);
            int weight = parcel.Weight;
            // 1: a parcel right at a limit counts as above it.
            int ret = _Base[slip == 1 ? (weight < Light ? 0 : weight < Heavy ? 1 : 2) : weight <= Light ? 0 : weight <= Heavy ? 1 : 2];
            // 2: doubled before the addition for abroad. 3: abroad is forgotten.
            if (parcel.Express && slip == 2) ret *= 2;
            if (parcel.Abroad && slip != 3) ret += _Abroad;
            if (parcel.Express && slip != 2) ret *= 2;
            // 4: the exception for light parcels is forgotten.
            if (parcel.Fragile && (weight > Light || slip == 4)) ret += _Fragile;
            // 5: the count of the sender is one off.
            if (_Hard && nth + (slip == 5 ? 1 : 0) > 2) ret -= _Less;
            // 6: the highest price is forgotten.
            return _Hard && slip != 6 ? Math.Min(ret, _Most) : ret;
        }
    }
}
