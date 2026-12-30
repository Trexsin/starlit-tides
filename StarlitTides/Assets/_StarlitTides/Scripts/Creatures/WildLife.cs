// WildLife: the seven newcomers, one per zone, each asking for something the other creatures don't.
//
//   Lantern Bay     moon terns     steal orbs from the chains; sail under a thief and it drops the light
//   Glow Reef       moon wells     domes of water that throw the boat aside, toward an orb or into the coral
//   Sunset Channel  flying fish    a curtain of them crosses the lane; its one gap moves with them
//   Orca Strait     frozen ship    its cracked mast falls to one side: go round, or race under it
//   Storm Reach     storm oarfish  lightning jumps between three heads and cuts out on a beat
//   Aurora Deep     glass squid    follow every turn and drink the lantern; lead them into rocks, or dash
//   Kraken Hollow   black smokers  vents blow in turn; sail onto a lit one to be thrown over the rocks
//
// Here are their templates (models from ObstacleKit.Wild, built once and pooled) and the behaviour the living ones
// share. EncounterDirector.Wild decides when they come and how they are laid out.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public enum Wild { Tern, MoonWell, FlyingFish, FrozenShip, Oarfish, GlassSquid, Smoker }

    public static class WildLife
    {
        static readonly Dictionary<Wild, GameObject> templates = new Dictionary<Wild, GameObject>();
        static readonly HashSet<Wild> pooled = new HashSet<Wild>();
        static EncounterDirector poolOwner;   // the pool goes with the scene
        static Transform root;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { templates.Clear(); pooled.Clear(); poolOwner = null; root = null; }

        public static GameObject Template(Wild kind)
        {
            GameObject t;
            if (templates.TryGetValue(kind, out t) && t != null) return t;
            if (root == null) { var r = new GameObject("Wild Templates"); r.SetActive(false); root = r.transform; }
            t = Build(kind);
            if (t != null) templates[kind] = t;
            return t;
        }

        public static T Spawn<T>(Wild kind, Vector3 at) where T : Component
        {
            GameObject t = Template(kind);
            GameObject go = t != null ? PoolManager.Spawn(t, at, Quaternion.identity) : null;
            return go != null ? go.GetComponent<T>() : null;
        }

        static int Ready(Wild kind)
        {
            switch (kind)
            {
                case Wild.Tern: return 3;
                case Wild.MoonWell: return 9;
                case Wild.FlyingFish: return 2;
                case Wild.Oarfish: return 3;
                case Wild.GlassSquid: return 8;
                case Wild.Smoker: return 12;
                default: return 1;
            }
        }

        /// <summary>Builds a creature's model and fills its pool a little at a time, before its zone begins.</summary>
        public static void Prewarm(Wild kind)
        {
            EncounterDirector host = EncounterDirector.Instance;
            if (host == null) return;
            if (poolOwner != host) { poolOwner = host; pooled.Clear(); }
            if (pooled.Add(kind)) host.StartCoroutine(Fill(kind));
        }

        static IEnumerator Fill(Wild kind)
        {
            var gap = new WaitForSeconds(0.15f);
            yield return gap;
            GameObject t = Template(kind);
            for (int i = 0; i < Ready(kind); i++) { yield return gap; PoolManager.AddCopy(t); }
        }

        static GameObject Build(Wild kind)
        {
            var go = new GameObject("Wild " + kind);
            go.transform.SetParent(root, false);
            Transform visual = new GameObject("Visual").transform;
            visual.SetParent(go.transform, false);
            if (!ObstacleKit.BuildWild(kind, visual)) { Object.Destroy(go); return null; }
            Obstacle o;
            switch (kind)
            {
                case Wild.Tern: o = Living<MoonTern>(go, 1f, 0f); break;
                case Wild.FlyingFish: o = Living<FlyingFish>(go, 1.2f, 0.13f); break;
                case Wild.Oarfish: o = Living<StormOarfish>(go, 1.2f, 0.17f); break;
                case Wild.GlassSquid: o = Living<GlassSquid>(go, 0.6f, 0f); break;
                case Wild.MoonWell: o = go.AddComponent<MoonWell>(); o.radius = MoonWell.Reach; o.lightDamage = 0f; break;
                case Wild.FrozenShip: o = go.AddComponent<FrozenShip>(); o.radius = 5f; o.lightDamage = 0.24f; break;
                default: o = go.AddComponent<BlackSmoker>(); o.radius = 1.6f; o.lightDamage = 0.22f; break;
            }
            o.visual = visual;
            o.bobAmplitude = 0f;
            o.despawnX = 70f;
            return go;
        }

        static T Living<T>(GameObject go, float radius, float damage) where T : WildCreature
        {
            T c = go.AddComponent<T>();
            c.type = ObstacleType.SeaCreature;
            c.radius = radius;
            c.lightDamage = damage;
            return c;
        }
    }

    /// <summary>Drives how a body bends (StarlitSwim.hlsl) on all of its parts at once.</summary>
    public class BodyMotion
    {
        static readonly int FlapId = Shader.PropertyToID("_Flap"), ArmsId = Shader.PropertyToID("_Arms"), PoseId = Shader.PropertyToID("_Pose");
        static MaterialPropertyBlock block;
        readonly Renderer[] parts;

        /// <summary>Wings: angle at the shoulder (rad, up), bend per metre out (rad).</summary>
        public float flap, bend;
        /// <summary>Wings folded back (rad).</summary>
        public float fold;
        /// <summary>Arms: how far they spread, how much they curl (m), where in the stroke they are (rad), their length (1 = as built).</summary>
        public float spread, curl, stroke, reach;
        /// <summary>The neck leaning to one side and forward (m at the head).</summary>
        public Vector2 lean;

        public BodyMotion(params Transform[] of)
        {
            var list = new List<Renderer>();
            foreach (Transform t in of) if (t != null) list.AddRange(t.GetComponentsInChildren<Renderer>(true));
            parts = list.ToArray();
        }

        public void Apply()
        {
            if (block == null) block = new MaterialPropertyBlock();
            block.Clear();
            block.SetVector(FlapId, new Vector4(flap, bend, 0f, 0f));
            block.SetVector(ArmsId, new Vector4(spread, curl, stroke, reach));
            block.SetVector(PoseId, new Vector4(fold, lean.x, lean.y, 0f));
            foreach (Renderer r in parts) if (r != null) r.SetPropertyBlock(block);
        }
    }

    /// <summary>What the living newcomers share: light stuns them (they go limp and sink), and they leave for good.</summary>
    public abstract class WildCreature : Obstacle
    {
        protected bool Stunned { get; private set; }
        protected bool Leaving { get; private set; }
        protected float Age { get; private set; }
        /// <summary>Seconds since it was stunned or began to leave.</summary>
        protected float StateAge { get; private set; }

        public override bool IsCreature { get { return true; } }
        public override bool Stunnable { get { return !Stunned && !Leaving; } }
        public override bool IsHostile { get { return Stunnable; } }
        protected override bool TracksApproach { get { return false; } }
        protected virtual int StunOrbs { get { return 1; } }

        protected static BoatController Boat { get { return BoatController.Instance; } }
        protected static float Tide { get { return SeaEventDirector.Tide; } }
        protected static float Water(Vector3 p) { return AbilitySystem.WaterHeight(p); }
        protected static bool Sailing { get { return GameManager.Instance != null && GameManager.Instance.IsPlaying; } }

        protected override void OnSpawned()
        {
            base.OnSpawned();
            transform.rotation = Quaternion.identity;
            if (visual != null) { visual.localPosition = Vector3.zero; visual.localRotation = Quaternion.identity; visual.localScale = Vector3.one; }
            NearMissAwarded = true;   // slipping past one is no feat of steering
            Stunned = Leaving = false;
            Age = StateAge = 0f;
        }

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            Age += dt;
            StateAge += dt;
        }

        protected void Leave()
        {
            if (Leaving) return;
            Leaving = true;
            StateAge = 0f;
        }

        public override void Stun(float seconds, Vector3 from)
        {
            if (!Stunnable || !isActiveAndEnabled) return;
            Stunned = true;
            StateAge = 0f;
            OnStunned(from);
            if (OrbSpawner.Instance != null && StunOrbs > 0) OrbSpawner.Instance.SpawnDrop(transform.position, StunOrbs);
        }

        protected virtual void OnStunned(Vector3 from) { }

        public override void Shove(Vector3 from, float metres) { Stun(1f, from); }

        public override void SendAway(Vector3 from) { if (!Stunned) Leave(); }
        public override void DragUnder(Vector3 from) { Stun(1.5f, from); }
    }
}
