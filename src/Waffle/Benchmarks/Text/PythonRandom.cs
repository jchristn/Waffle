namespace Waffle.Benchmarks.Text
{
    using System;
    using System.Numerics;

    /// <summary>
    /// The random numbers of Python (MT19937) for a small seed, so that a port of a sampling algorithm can be compared with the original. Not
    /// thread safe.
    /// </summary>
    internal sealed class PythonRandom
    {
        private const int _Size = 624;
        private readonly uint[] _State = new uint[_Size];
        private int _Index = _Size;
        private double? _NextGauss = null;

        internal PythonRandom(uint seed)
        {
            _State[0] = 19650218;
            for (uint i = 1; i < _Size; i++) _State[i] = 1812433253 * (_State[i - 1] ^ (_State[i - 1] >> 30)) + i;
            int at = 1;
            for (int k = 0; k < _Size; k++)
            {
                _State[at] = (_State[at] ^ ((_State[at - 1] ^ (_State[at - 1] >> 30)) * 1664525)) + seed;
                if (++at < _Size) continue;
                _State[0] = _State[_Size - 1];
                at = 1;
            }
            for (int k = 0; k < _Size - 1; k++)
            {
                _State[at] = (_State[at] ^ ((_State[at - 1] ^ (_State[at - 1] >> 30)) * 1566083941)) - (uint)at;
                if (++at < _Size) continue;
                _State[0] = _State[_Size - 1];
                at = 1;
            }
            _State[0] = 0x80000000;
        }

        internal double NextDouble()
        {
            uint a = Next() >> 5;
            uint b = Next() >> 6;
            return (a * 67108864.0 + b) * (1.0 / 9007199254740992.0);
        }

        internal double NextGauss()
        {
            if (_NextGauss != null)
            {
                double kept = _NextGauss.Value;
                _NextGauss = null;
                return kept;
            }
            double angle = NextDouble() * 2 * Math.PI;
            double radius = Math.Sqrt(-2.0 * Math.Log(1.0 - NextDouble()));
            _NextGauss = Math.Sin(angle) * radius;
            return Math.Cos(angle) * radius;
        }

        // An index below the count, as random.choice picks it.
        internal int NextIndex(int count)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
            int bits = 32 - BitOperations.LeadingZeroCount((uint)count);
            uint r;
            do r = Next() >> (32 - bits);
            while (r >= (uint)count);
            return (int)r;
        }

        private uint Next()
        {
            if (_Index >= _Size)
            {
                for (int i = 0; i < _Size; i++)
                {
                    uint x = (_State[i] & 0x80000000) | (_State[(i + 1) % _Size] & 0x7fffffff);
                    _State[i] = _State[(i + 397) % _Size] ^ (x >> 1) ^ ((x & 1) == 0 ? 0 : 0x9908b0df);
                }
                _Index = 0;
            }
            uint y = _State[_Index++];
            y ^= y >> 11;
            y ^= (y << 7) & 0x9d2c5680;
            y ^= (y << 15) & 0xefc60000;
            return y ^ (y >> 18);
        }
    }
}
