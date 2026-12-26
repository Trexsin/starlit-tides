// ObstacleKit, the models sea events use (RoamingEvents.cs): a scallop shell that opens, a treasure
// chest, a star geode and a market raft. Built in code like the course pieces and from the same
// materials, but with nothing solid about them: the event decides what touching one means.
// (The event hands each one to EventProps.Adopt, which floats it and clears it.)

using UnityEngine;

namespace StarlitTides
{
    public static partial class ObstacleKit
    {
        static GameObject Prop(string name)
        {
            return FindSources() ? new GameObject("Event " + name) : null;
        }

        static Transform Hinge(Transform parent, Vector3 at)
        {
            Transform t = Child(parent, "Lid").transform;
            t.localPosition = at;
            return t;
        }

        // One valve of a scallop: a ribbed fan, hinged at the origin and opening toward -Z.
        static Mesh Valve()
        {
            return Cached("ScallopValve", () =>
            {
                const int around = 36, rings = 6;
                const float R = 1.55f, H = 0.5f;
                var mb = new MeshBuilder(2) { SmoothGroup = 1, SmoothAngle = 50f };
                System.Func<int, int, Vector3> at = (i, s) =>
                {
                    float v = i / (float)rings, u = s / (float)around * 2f - 1f;
                    float rib = Mathf.Cos(u * Mathf.PI * 9f);
                    float a = u * 82f * Mathf.Deg2Rad, r = R * v * (1f + 0.035f * rib * v) * (1f - 0.12f * u * u);
                    float h = H * Mathf.Sin(Mathf.PI * Mathf.Pow(v, 0.75f)) * (1f - 0.45f * u * u) + 0.05f * rib * v * (1f - v * 0.5f);
                    return new Vector3(Mathf.Sin(a) * r, h, -Mathf.Cos(a) * r);
                };
                for (int i = 0; i < rings; i++)
                    for (int s = 0; s < around; s++)
                    {
                        Vector3 a = at(i, s), b = at(i + 1, s), c = at(i + 1, s + 1), d = at(i, s + 1);
                        mb.SmoothGroup = 1;
                        mb.Quad(0, a, b, c, d, Vector3.up);
                        mb.SmoothGroup = 2;
                        Vector3 down = Vector3.down * 0.04f;
                        mb.Quad(1, a + down, d + down, c + down, b + down, Vector3.down);
                    }
                return mb.ToMesh("Event Scallop");
            });
        }

        /// <summary>A scallop shell, 3 m across, closed. Turn 'lid' about X to open it (0 shut, 70 wide open); 'pearl' is the light inside.</summary>
        public static GameObject Shell(out Transform lid, out GameObject pearl)
        {
            lid = null; pearl = null;
            GameObject go = Prop("Shell");
            if (go == null) return null;
            Material inside = Stone("ScallopInside", new Color(0.95f, 0.78f, 0.8f), NoAccent, new Color(0.16f, 0.09f, 0.11f));
            MeshRenderer bottom = Part(go.transform, "Bottom", Valve(), ShellIvory, inside);
            bottom.transform.localScale = new Vector3(1f, -0.8f, 1f);
            lid = Hinge(go.transform, new Vector3(0f, 0.04f, 0f));
            Part(lid, "Top", Valve(), ShellIvory, inside);
            MeshRenderer p = PropLook.Child(go.transform, "Pearl", OctPearl(), PropLook.Shared(new Color(2.2f, 1.9f, 1.4f), 1.2f, 0.8f));
            p.transform.localPosition = new Vector3(0f, 0.18f, -0.85f);
            pearl = p.gameObject;
            go.transform.localScale = Vector3.one * 1.45f;
            return go;
        }

        static Mesh OctPearl()
        {
            return Cached("EventPearl", () =>
            {
                var mb = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 80f };
                ProcMesh.Icosphere(mb, 0, Vector3.zero, 0.42f, 2, 5, 0f, Vector3.one);
                return mb.ToMesh("Event Pearl");
            });
        }

        /// <summary>A treasure chest, 2.4 m wide, facing the boat. Turn 'lid' about X to open it; 'glow' is the light inside.</summary>
        public static GameObject Chest(out Transform lid, out Transform glow)
        {
            lid = glow = null;
            GameObject go = Prop("Chest");
            if (go == null) return null;
            Material gold = Stone("ChestGold", new Color(0.85f, 0.6f, 0.25f), NoAccent, new Color(0.3f, 0.17f, 0.04f));
            Material wood = Solid("ChestWood", barkSrc, new Color(0.42f, 0.2f, 0.14f), NoAccent);
            Mesh box = Cached("ChestBox", () =>
            {
                var mb = new MeshBuilder(2) { SmoothGroup = 0 };
                mb.ChamferBox(0, new Vector3(0f, 0.35f, 0f), new Vector3(2f, 0.9f, 1.2f), 0.05f);
                for (int i = -1; i <= 1; i++) mb.ChamferBox(1, new Vector3(i * 0.85f, 0.35f, 0f), new Vector3(0.16f, 0.95f, 1.27f), 0.03f);
                mb.ChamferBox(1, new Vector3(0f, 0.78f, 0f), new Vector3(2.07f, 0.1f, 1.27f), 0.02f);
                mb.ChamferBox(1, new Vector3(0f, 0.6f, -0.64f), new Vector3(0.34f, 0.4f, 0.1f), 0.03f);
                return mb.ToMesh("Event Chest Box");
            });
            Mesh top = Cached("ChestLid", () =>
            {
                // Half a barrel, its hinge along the back edge.
                var mb = new MeshBuilder(2);
                const int n = 10;
                System.Func<int, float, Vector2> arc = (i, r) => new Vector2(-0.6f - Mathf.Cos(i / (float)n * Mathf.PI) * r, Mathf.Sin(i / (float)n * Mathf.PI) * r * 0.85f);
                System.Action<int, float, float, float, int> slab = (sub, x0, x1, r, group) =>
                {
                    for (int i = 0; i < n; i++)
                    {
                        Vector2 a = arc(i, r), b = arc(i + 1, r);
                        Vector3 mid = new Vector3(0f, (a.y + b.y) * 0.5f, (a.x + b.x) * 0.5f + 0.6f);
                        mb.SmoothGroup = group; mb.SmoothAngle = 40f;
                        mb.Quad(sub, new Vector3(x0, a.y, a.x), new Vector3(x1, a.y, a.x), new Vector3(x1, b.y, b.x), new Vector3(x0, b.y, b.x), mid);
                        mb.SmoothGroup = 0;
                        Vector3 c0 = new Vector3(x0, 0f, -0.6f), c1 = new Vector3(x1, 0f, -0.6f);
                        mb.Triangle(sub, c0, new Vector3(x0, a.y, a.x), new Vector3(x0, b.y, b.x), Vector3.left);
                        mb.Triangle(sub, c1, new Vector3(x1, a.y, a.x), new Vector3(x1, b.y, b.x), Vector3.right);
                    }
                    mb.Quad(sub, new Vector3(x0, 0f, -1.2f), new Vector3(x1, 0f, -1.2f), new Vector3(x1, 0f, 0f), new Vector3(x0, 0f, 0f), Vector3.down);
                };
                slab(0, -1f, 1f, 0.6f, 1);
                for (int i = -1; i <= 1; i++) slab(1, i * 0.85f - 0.08f, i * 0.85f + 0.08f, 0.64f, 3 + i);
                return mb.ToMesh("Event Chest Lid");
            });
            Part(go.transform, "Box", box, wood, gold);
            lid = Hinge(go.transform, new Vector3(0f, 0.82f, 0.6f));
            Part(lid, "Top", top, wood, gold);
            MeshRenderer g = PropLook.Child(go.transform, "Treasure", OctPearl(), PropLook.Shared(new Color(2.4f, 1.6f, 0.5f), 0.9f, 1f));
            g.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            glow = g.transform;
            go.transform.localScale = Vector3.one * 1.2f;
            return go;
        }

        /// <summary>A star geode: gold and sea-green crystals on a dark rock, clearly not one of the zone's own.</summary>
        public static GameObject Geode()
        {
            GameObject go = Prop("Geode");
            if (go == null || Template(Piece.Crystal) == null) return go;   // (building the piece makes its meshes)
            Mesh rock = Cached("CrystalRock", () => null), crystals = Cached("Crystals", () => null);
            if (rock != null) Part(go.transform, "Rock", rock, Stone("DeepRock", new Color(0.14f, 0.13f, 0.2f), NoAccent));
            if (crystals != null)
            {
                GlowPart(go.transform, "Crystals", crystals, Lamp("GeodeCrystal", new Color(0.9f, 0.6f, 0.2f), new Color(1.05f, 0.55f, 0.08f)), Vector3.zero, 0.8f);
            }
            return go;
        }

        /// <summary>A market stall on a raft, with a lantern hung in its front.</summary>
        public static GameObject MarketRaft(int look)
        {
            GameObject go = Prop("Market Raft");
            if (go == null) return null;
            Vector3 hook = new Vector3(0f, 2.15f, -0.8f);
            Mesh stall = Cached("MarketStall" + look, () => { Vector3 h; return ProcMesh.MarketStall(20 + look, out h); });
            Mesh raft = Cached("MarketRaft", () =>
            {
                var mb = new MeshBuilder(1) { SmoothGroup = 0 };
                for (int i = 0; i < 6; i++) mb.ChamferBox(0, new Vector3(0f, 0.02f * (i % 2), -1.5f + i * 0.6f), new Vector3(4.5f - 0.3f * (i % 2), 0.26f, 0.55f), 0.05f);
                return mb.ToMesh("Event Market Raft");
            });
            Color[] cloth = { new Color(0.62f, 0.2f, 0.24f), new Color(0.2f, 0.32f, 0.58f), new Color(0.5f, 0.34f, 0.6f) };
            Part(go.transform, "Raft", raft, Driftwood);
            Part(go.transform, "Stall", stall, WreckWood, Stone("StallCloth" + look % 3, cloth[look % 3], NoAccent, cloth[look % 3] * 0.25f)).transform.localPosition = new Vector3(0f, 0.12f, 0.2f);
            GlowPart(go.transform, "Lantern Left", PropMeshes.Get(PropShape.Lantern), GoldLamp, hook + Vector3.left * 1.1f, 0.5f);
            GlowPart(go.transform, "Lantern Right", PropMeshes.Get(PropShape.Lantern), GoldLamp, hook + Vector3.right * 1.1f, 0.5f);
            return go;
        }
    }
}
