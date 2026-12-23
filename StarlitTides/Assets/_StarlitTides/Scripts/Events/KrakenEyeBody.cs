// KrakenEyeBody: the Kraken's eye as something light can reach (Events/Kraken.cs).
//
// Bosses shrug off stuns (BossBody), except the Kraken while its eye has surfaced beside the boat in
// the "Ink and the Eye" phase: then this body is stunnable, and a stun goes to BossDirector.BossStunned
// (calm, and the Kraken flinches and drops orbs).

namespace StarlitTides
{
    public class KrakenEyeBody : BossBody
    {
        /// <summary>True while the eye is up beside the boat (the stun window).</summary>
        public bool open;

        public override bool Stunnable { get { return open; } }
        public override bool IsCreature { get { return open; } }
        public override bool IsHostile { get { return open; } }
    }
}
