// SeaEvent: something the sea does to you, whether you like it or not.
//
// Each zone has a small deck of them (SeaEventDirector). When the pacing
// director reaches the zone's sea-event beat, one is drawn and runs as a
// coroutine for 20-30 s. Most hold the creature encounters while they run, so
// the event is the challenge. An event spawns through the director's helpers
// (orbs, glow props that drift with the sea, ripples) and puts the world back
// in Cleanup(), which also runs if the run ends mid-event.

using System.Collections;
using UnityEngine;

namespace StarlitTides
{
    public abstract class SeaEvent
    {
        /// <summary>Banner title.</summary>
        public abstract string Title { get; }
        /// <summary>One line under the progress bar: what to do.</summary>
        public abstract string Hint { get; }
        public virtual Color Tint { get { return new Color(0.62f, 0.9f, 1f); } }
        /// <summary>No creature encounters start while it runs.</summary>
        public virtual bool HoldsEncounters { get { return true; } }
        /// <summary>The sea strikes at the boat now and then while it runs (false for a pure gift).</summary>
        public virtual bool SeaLashes { get { return true; } }

        public abstract IEnumerator Run(SeaEventDirector d);
        public virtual void Cleanup(SeaEventDirector d) { }
    }
}
