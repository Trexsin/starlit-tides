// Guarded numbers: values a memory editor can't find or freeze.
//
// Programs like Cheat Engine look through the game's memory for a number shown on
// screen (the score, the light, the pearls), then change it or hold it still. These
// store the number scrambled with a new random mask on every write, plus a check
// value. Searching for "4210" finds nothing, and changing the stored bits by hand
// breaks the check: the value then reads as 0 and RunGuard is told.
//
// They work like plain fields:
//   GuardedInt orbs;  orbs.Value++;  if (orbs.Value > 5) ...

using System;

namespace StarlitTides
{
    /// <summary>64 scrambled bits. Use GuardedInt, GuardedFloat or GuardedDouble.</summary>
    public struct GuardedBits
    {
        long masked, mask;
        int check;

        static ulong state = ((ulong)DateTime.UtcNow.Ticks ^ ((ulong)(uint)Environment.TickCount << 32)) | 1UL;

        // xorshift: quick, never 0, and unlike UnityEngine.Random it doesn't disturb the game's own random numbers.
        static long NextMask()
        {
            state ^= state << 13;
            state ^= state >> 7;
            state ^= state << 17;
            return unchecked((long)state);
        }

        static int Check(long bits, long mask)
        {
            unchecked
            {
                ulong h = ((ulong)bits ^ 0x9E3779B97F4A7C15UL) * 0xBF58476D1CE4E5B9UL;
                h ^= (h >> 29) ^ (ulong)mask;
                h *= 0x94D049BB133111EBUL;
                return (int)(h >> 32);
            }
        }

        // (mask 0 = never written: a new field reads as 0, like any other number)
        public bool Intact { get { return mask == 0 ? masked == 0 && check == 0 : check == Check(masked ^ mask, mask); } }

        public long Bits
        {
            get
            {
                if (Intact) return masked ^ mask;
                RunGuard.MarkTampered(RunGuard.Memory, "a value changed in memory");
                return 0;
            }
            set
            {
                mask = NextMask();
                masked = value ^ mask;
                check = Check(value, mask);
            }
        }
    }

    public struct GuardedInt
    {
        GuardedBits g;
        public GuardedInt(int value) { g = new GuardedBits(); g.Bits = value; }
        public bool Intact { get { return g.Intact; } }
        public int Value { get { return (int)g.Bits; } set { g.Bits = value; } }
    }

    public struct GuardedFloat
    {
        GuardedBits g;
        public float Value { get { return BitConverter.Int32BitsToSingle((int)g.Bits); } set { g.Bits = BitConverter.SingleToInt32Bits(value); } }
    }

    public struct GuardedDouble
    {
        GuardedBits g;
        public double Value { get { return BitConverter.Int64BitsToDouble(g.Bits); } set { g.Bits = BitConverter.DoubleToInt64Bits(value); } }
    }
}
