// SeaEvent: something the sea does to you, whether you like it or not.
//
// Each zone has a small deck of them (SeaEventDirector). When the pacing
// director reaches the zone's sea-event beat, one is drawn and runs as a
// coroutine for 20-30 s. Most hold the creature encounters while they run, so
// the event is the challenge. An event spawns through the director's helpers
// (orbs, glow props that drift with the sea, ripples) and puts the world back
// in Cleanup(), which also runs if the run ends mid-event.
//
// Each one is played for a prize of its own (SeaPrizes), named before it starts.

using System.Collections;
using UnityEngine;

namespace StarlitTides
{
    public abstract class SeaEvent
    {
        /// <summary>Banner title.</summary>
        public abstract string Title { get; }
        /// <summary>What to do, in a few plain words (LittleStar says it).</summary>
        public abstract string Hint { get; }
        /// <summary>Something to get away from, rather than something to go for (LittleStar's colour).</summary>
        public virtual bool Danger { get { return false; } }
        public virtual Color Tint { get { return new Color(0.62f, 0.9f, 1f); } }
        /// <summary>No creature encounters start while it runs.</summary>
        public virtual bool HoldsEncounters { get { return true; } }
        /// <summary>The sea strikes at the boat now and then while it runs (false for a pure gift).</summary>
        public virtual bool SeaLashes { get { return true; } }

        /// <summary>What it is played for, on top of light, points and XP.</summary>
        public virtual Prize Prize { get { return Prize.None; } }
        /// <summary>An event about gathering light: the orbs that win it (0 = it is about not being hit).</summary>
        public virtual int Gather { get { return 0; } }
        /// <summary>How it is going, for the small count under the zone's name: "7 / 12". Null shows nothing.</summary>
        public virtual string Progress(SeaEventDirector d)
        {
            return Gather > 0 ? Mathf.Min(d.CaughtThisEvent, Gather) + " / " + Gather : null;
        }

        /// <summary>Roaming events (they turn up in any zone): the first stage of the voyage they are fair in.</summary>
        public virtual int FromStage { get { return 0; } }

        public abstract IEnumerator Run(SeaEventDirector d);
        public virtual void Cleanup(SeaEventDirector d) { }
    }
}
