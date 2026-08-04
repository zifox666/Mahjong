using System;

namespace Mahjong.Core.Random
{
    public interface IRandomSource
    {
        int NextInt(int exclusiveMax);
    }

    /// <summary>Small deterministic PRNG whose output is stable across Unity and .NET runtimes.</summary>
    public sealed class Pcg32Random : IRandomSource
    {
        private ulong _state;
        private readonly ulong _increment;

        public Pcg32Random(long seed, ulong stream = 1442695040888963407UL)
        {
            _increment = (stream << 1) | 1UL;
            _state = 0;
            NextUInt();
            _state += unchecked((ulong)seed);
            NextUInt();
        }

        public int NextInt(int exclusiveMax)
        {
            if (exclusiveMax <= 0)
                throw new ArgumentOutOfRangeException(nameof(exclusiveMax));

            uint bound = (uint)exclusiveMax;
            uint threshold = unchecked((uint)(-bound)) % bound;
            while (true)
            {
                uint value = NextUInt();
                if (value >= threshold)
                    return (int)(value % bound);
            }
        }

        private uint NextUInt()
        {
            ulong oldState = _state;
            _state = unchecked(oldState * 6364136223846793005UL + _increment);
            uint xorShifted = (uint)(((oldState >> 18) ^ oldState) >> 27);
            int rotation = (int)(oldState >> 59);
            return (xorShifted >> rotation) | (xorShifted << ((-rotation) & 31));
        }
    }
}
