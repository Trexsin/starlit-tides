// IceRoad: the Frostveil Crane's own ability, from its second form on (SkinForms). It isn't a card: it
// has a key of its own (StarlitInput.PowerKey) and takes no slot.
//
// The lane the boat is in freezes for 4 seconds of sailing (6 in the third form). The ice lies on the sea
// and drifts back with it, so the road ends when its far end has passed. While the boat is on it
//   - no creature begins an attack (AttackDirector.TryBeginStrike), and one already on its way slides off
//   - rocks, waves and guardians still hurt
// Steering off the ice gives all that up until the boat is back on it.

using UnityEngine;

namespace StarlitTides
{
    public class IceRoad : Ability
    {
        public const string CardId = "ice_road";

        public IceRoad(AbilitySystem s) : base(s) { }
        public override string Id { get { return CardId; } }
        public override bool FromCard { get { return false; } }
        public override int HeldRank { get { return SkinForms.ButtonRank(CardId); } }
        public override int Key { get { return StarlitInput.PowerKey; } }
        public override bool Recharges { get { return false; } }
        public override bool Echoes { get { return false; } }

        /// <summary>The boat is on the ice: creatures leave it alone.</summary>
        public static bool Under { get; private set; }

        const float HalfWidth = 3.6f, Behind = 9f, Drawn = 64f, RowGap = 1.6f, FreezeSpeed = 130f, Height = 0.13f;
        const int Across = 9, Rows = (int)((Drawn + Behind) / RowGap) + 2;
        static readonly Color Frost = new Color(0.7f, 1.3f, 2f);

        Transform road;
        Mesh mesh;
        Vector3[] verts, normals;
        Vector2[] uvs;
        float x;                     // the middle of the road
        float near, far, front;      // its two ends, and how far it has frozen so far (world z)
        float drifted;               // how far the ice has come: its cracks and edges stay in place on it
        float onIce, sailed;         // seconds the boat was on it, and seconds it lay under or ahead of the boat
        bool lying, hit;
        float moteTimer;

        protected override void OnGained() { BoatController.OnHit -= HandleHit; BoatController.OnHit += HandleHit; }
        protected override void OnLost() { BoatController.OnHit -= HandleHit; }
        void HandleHit(Obstacle o) { hit = true; }

        // An attack is on its way.
        public override bool WouldCatch(Vector3 b)
        {
            return !lying && HuntersWithin(b, 22f, 2);
        }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(60f, 50f);
            if (!playing) return;            // (cards, pause: it lies where it was)
            wait -= dt * Haste;
            Vector3 b = boat.transform.position;
            if (Called()) Freeze(b);
            if (!lying) return;

            float tide = OceanController.Instance != null ? OceanController.Instance.tideSpeed : 8f;
            near -= tide * dt; far -= tide * dt; drifted += tide * dt;
            front = Mathf.Min(far, front + (FreezeSpeed - tide) * dt);
            bool passed = far < b.z;
            Under = !passed && !boat.IsAirborne && Mathf.Abs(b.x - x) < HalfWidth && b.z < front;
            if (!passed) { sailed += dt; if (Under) onIce += dt; }
            if (far < b.z - Behind)
            {
                Hide();
                if (!hit && onIce > sailed * 0.6f) SkinForms.Count(SkinForms.On.Crossing);
                return;
            }
            Draw(b.z);

            moteTimer -= dt;
            if (moteTimer > 0f || passed) return;
            moteTimer = 0.07f;
            float side = Random.value < 0.5f ? -1f : 1f;
            Vector3 edge = new Vector3(x + side * HalfWidth, 0f, Mathf.Min(front, b.z + Random.Range(-2f, 26f)));
            edge.y = AbilitySystem.WaterHeight(edge) + 0.3f;
            AbilityFx.Motes(edge, 1, Frost * 0.7f, 0.8f, 0.9f, 0.26f);
        }

        /// <summary>A creature that was already on its way slides off the ice.</summary>
        public override bool TryBlock(Obstacle o)
        {
            return Under && !(o is BossBody) && (o.type == ObstacleType.SeaCreature || o.type == ObstacleType.Jellyfish);
        }

        void Freeze(Vector3 b)
        {
            if (road == null && !Build()) return;
            wait = cooldown;
            LastFired = Time.time;
            float tide = OceanController.Instance != null ? OceanController.Instance.tideSpeed : 8f;
            x = b.x;
            near = b.z - 3f;
            front = b.z + 2f;
            far = b.z + tide * R(4f, 6f);
            drifted = Random.Range(0f, 500f);
            onIce = sailed = moteTimer = 0f;
            hit = false;
            lying = true;
            road.gameObject.SetActive(true);
            Draw(b.z);
            AbilityFx.Flare(b + Vector3.up * 0.8f, 6f, Frost, 0.35f);
            AbilityFx.Sparks(b + Vector3.up * 0.4f, 30, Frost, 8f, 0.5f, 0.18f);
            AbilitySystem.Ripple(b, 6f, 1.4f, 1f);
            Haptics.Play(Haptics.Kind.Medium);
            if (HudView.Instance != null) HudView.Instance.Popup("Ice road");
        }

        // ------------------------------------------------------------------ the ice

        bool Build()
        {
            Material ice = Resources.Load<Material>("IceRoad");
            if (ice == null) return false;
            var go = new GameObject("Ice Road");
            road = go.transform;
            road.SetParent(sys.transform, false);
            road.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            mesh = new Mesh { name = "Ice Road" };
            mesh.MarkDynamic();
            verts = new Vector3[Rows * Across];
            normals = new Vector3[verts.Length];
            uvs = new Vector2[verts.Length];
            var tris = new int[(Rows - 1) * (Across - 1) * 6];
            int n = 0;
            for (int r = 0; r < Rows - 1; r++)
                for (int c = 0; c < Across - 1; c++)
                {
                    int i = r * Across + c;
                    tris[n++] = i; tris[n++] = i + Across; tris[n++] = i + 1;
                    tris[n++] = i + 1; tris[n++] = i + Across; tris[n++] = i + Across + 1;
                }
            mesh.vertices = verts;
            mesh.triangles = tris;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer rend = go.AddComponent<MeshRenderer>();
            rend.sharedMaterial = ice;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return true;
        }

        static float Hash(float i) { return Mathf.Repeat(Mathf.Sin(i * 12.9898f) * 43758.5453f, 1f); }

        // Rows of points laid on the waves. Each row belongs to one place on the ice and drifts back with it,
        // so the broken edges travel with the sea and don't swim along the road.
        void Draw(float boatZ)
        {
            float from = Mathf.Max(near, boatZ - Behind), to = Mathf.Max(from + 0.1f, Mathf.Min(front, boatZ + Drawn));
            float first = Mathf.Floor((from + drifted) / RowGap);
            for (int r = 0; r < Rows; r++)
            {
                float id = first + r;
                float z = Mathf.Clamp(id * RowGap - drifted, from, to);
                // It runs out in points at both ends.
                float tip = Mathf.Min(1f, Mathf.Min(to - z, z - from) / 5f);
                float wide = Mathf.Lerp(0.15f, 1f, Mathf.Sqrt(Mathf.Max(0f, tip)));
                float left = -HalfWidth * wide - Hash(id) * 0.8f * wide, right = HalfWidth * wide + Hash(id + 77.7f) * 0.8f * wide;
                for (int c = 0; c < Across; c++)
                {
                    int i = r * Across + c;
                    bool rim = c == 0 || c == Across - 1;
                    float t = Mathf.Clamp01((c - 1f) / (Across - 3f));
                    Vector3 p = new Vector3(x + Mathf.Lerp(left, right, t) + (rim ? (c == 0 ? -0.12f : 0.12f) : 0f), 0f, z);
                    p.y = AbilitySystem.WaterHeight(p) + (rim ? -0.3f : Height);
                    verts[i] = p;
                    normals[i] = Vector3.up;
                    uvs[i] = new Vector2(t, (z + drifted) / 14f);
                }
            }
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.RecalculateBounds();
        }

        public override void Hide()
        {
            Under = lying = false;
            if (road != null && road.gameObject.activeSelf) road.gameObject.SetActive(false);
        }
    }
}
