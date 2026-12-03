// GameRandom: seeded random numbers for gameplay.
//
// Everything that shapes the sea you play (orb chains, rocks and logs, which
// creatures come and how they attack, golden stars) draws from one of these
// streams instead of UnityEngine.Random. Each system has its own stream, so
// one system drawing more numbers never changes what another one gets, and
// purely visual randomness (splashes, ripples, bobbing) stays on
// UnityEngine.Random so effects can't change the sea.
//
// Every run is re-seeded in GameManager.StartRun: from the clock normally, or
// from NextRunSeed when it is set (the same seed gives the same spawns and
// encounters; positions that depend on where the boat is will still differ).

using System;

namespace StarlitTides
{
    public static class GameRandom
    {
        public sealed class Stream
        {
            Random random;

            public Stream(int seed) { random = new Random(seed); }

            /// <summary>0 (inclusive) to 1 (exclusive).</summary>
            public float Value { get { return (float)random.NextDouble(); } }

            /// <summary>-1 or +1.</summary>
            public float Sign { get { return random.NextDouble() < 0.5 ? -1f : 1f; } }

            /// <summary>min to max (floats, like UnityEngine.Random.Range).</summary>
            public float Range(float min, float max) { return min + (max - min) * (float)random.NextDouble(); }

            /// <summary>min (inclusive) to max (exclusive), like UnityEngine.Random.Range for ints.</summary>
            public int Range(int min, int max) { return max <= min ? min : random.Next(min, max); }
        }

        /// <summary>Orb chains, rocks and logs.</summary>
        public static Stream Spawn { get; private set; }
        /// <summary>Creature encounters and their attacks.</summary>
        public static Stream Encounter { get; private set; }
        /// <summary>Golden stars and Starburst.</summary>
        public static Stream Power { get; private set; }
        /// <summary>Card offers.</summary>
        public static Stream Offers { get; private set; }

        public static int Seed { get; private set; }
        /// <summary>Set before a run starts to play a chosen seed (e.g. a daily voyage). Cleared when used.</summary>
        public static int? NextRunSeed;

        static GameRandom()
        {
            Begin(Environment.TickCount);
        }

        /// <summary>Called by GameManager.StartRun before anything spawns.</summary>
        public static void BeginRun()
        {
            int seed = NextRunSeed ?? Environment.TickCount;
            NextRunSeed = null;
            Begin(seed);
        }

        static void Begin(int seed)
        {
            Seed = seed;
            Spawn = new Stream(Mix(seed, 1));
            Encounter = new Stream(Mix(seed, 2));
            Power = new Stream(Mix(seed, 3));
            Offers = new Stream(Mix(seed, 4));
        }

        // Spreads one seed into unrelated seeds per stream.
        static int Mix(int seed, int stream)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B1u + (uint)stream * 0x85EBCA77u;
                h ^= h >> 15; h *= 0x2C1B3C6Du;
                h ^= h >> 12; h *= 0x297A2D39u;
                h ^= h >> 15;
                return (int)(h & 0x7FFFFFFF);
            }
        }
    }
}
