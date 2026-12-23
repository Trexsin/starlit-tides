// ObstacleKit, Kraken Hollow: the dens, the argonaut shells and the Kraken's own arms rising through the course.
//
//   DenIslet, DenRock   dark violet-flecked rock; in some copies an octopus watches from a den (DenEyes)
//   Argonaut            a paper-white spiral shell drifting on the swell, a small octopus peeking out
//   ArmTip              an arm tip standing out of the water, swaying (static, slides, or rises)
//   WrappedHull         a sunken hull with an arm arched over it
//   Arm                 a tall arm that slams down across the lane (CourseMotion.Topple)
//   SweepArm            two arms lying on the water from a sunken knot, turning (Spin)
//   GraspArms           two arms that close over a channel and open again (Pulse)
//   ArmArch             two arms crossing overhead: the doorway of the Forest of Arms
//
// Every arm is a TentacleRig painted by StarlitCephalopod, posed by ArmPiece from the
// course piece's own state, so the hitboxes stay the course's colliders.

using UnityEngine;

namespace StarlitTides
{
    public static partial class ObstacleKit
    {
        static Material DenStone { get { return Stone("DenIslet", new Color(0.44f, 0.35f, 0.52f), new Color(0.66f, 0.38f, 0.62f), new Color(0.07f, 0.035f, 0.1f)); } }
        static Material DenLip { get { return Stone("DenLip", new Color(0.36f, 0.28f, 0.42f), new Color(0.58f, 0.3f, 0.52f), new Color(0.05f, 0.025f, 0.07f)); } }
        static Material CyanPolyp { get { return Lamp("CyanPolyp", new Color(0.4f, 0.9f, 1f), new Color(0.4f, 1.6f, 2.2f)); } }
        static Material ShellIvory { get { return Stone("ArgoShell", new Color(0.95f, 0.88f, 0.74f), new Color(0.5f, 0.28f, 0.14f), new Color(0.2f, 0.16f, 0.11f)); } }
        static Material DenDark { get { return Stone("DenDark", new Color(0.015f, 0.01f, 0.02f), NoAccent); } }
        static Material VioletCoral { get { return Lamp("VioletCoral", new Color(0.8f, 0.4f, 1f), new Color(1.5f, 0.45f, 2.1f)); } }
        static Material ArmMaterial { get { return OctopusKit.MaterialFor(OctopusKit.CourseArm); } }

        // ---- helpers ----

        // An arm whose base sits at 'at', reaching along 'along' with its suckers toward 'suckers'.
        static TentacleRig CourseArm(Transform parent, string name, Vector3 at, Vector3 along, Vector3 suckers,
                                     float length, float radius, int joints, int sides, float sucker, int seed, TentacleRig.Pose pose,
                                     Material material = null, float heft = 1f)
        {
            Transform mount = Child(parent, name + " Mount").transform;
            mount.localPosition = at;
            mount.localRotation = Quaternion.LookRotation(along, -suckers);
            var shape = new TentacleRig.Shape
            {
                length = length, baseRadius = radius * heft, tipRadius = radius * (heft > 1f ? 0.12f : 0.07f), taper = heft > 1f ? 0.9f : 1.15f,
                joints = joints, sides = sides,
                suckerSize = sucker, suckerSpacing = 2.7f, suckerTo = 0.84f, webWidth = 0f, seed = seed,
            };
            TentacleRig rig = TentacleRig.Create(mount, shape, material != null ? material : ArmMaterial, name);
            rig.pose = pose;
            return rig;
        }

        // One of the Kraken's own arms: heavy, 1.4x the given radius (still inside each piece's colliders)
        // and slow to thin, like the real thing.
        static TentacleRig KrakenArm(Transform parent, string name, Vector3 at, Vector3 along, Vector3 suckers,
                                     float length, float radius, int joints, int sides, float sucker, int seed, TentacleRig.Pose pose)
        {
            return CourseArm(parent, name, at, along, suckers, length, radius, joints, sides, sucker, seed, pose, null, 1.4f);
        }

        static TentacleRig.Pose ArmPose(float curl, float tipCurl, float wave, float sway)
        {
            TentacleRig.Pose p = TentacleRig.Pose.Rest;
            p.curl = curl; p.tipCurl = tipCurl; p.wave = wave; p.sway = sway;
            return p;
        }

        static ArmPiece Arms(CourseObstacle ob, ArmPiece.Role role, params TentacleRig[] rigs)
        {
            ArmPiece a = ob.gameObject.AddComponent<ArmPiece>();
            a.ob = ob; a.role = role; a.rigs = rigs;
            a.rest = new TentacleRig.Pose[rigs.Length];
            for (int i = 0; i < rigs.Length; i++) a.rest[i] = rigs[i].pose;
            return a;
        }

        // The nearest point of a rock's surface toward -Z (the boat's side) at (x, y).
        static float FrontZ(Mesh mesh, float x, float y, float near)
        {
            float best = 0f;
            bool any = false;
            foreach (Vector3 v in mesh.vertices)
                if (Mathf.Abs(v.x - x) < near && Mathf.Abs(v.y - y) < near && (!any || v.z < best)) { best = v.z; any = true; }
            return best;
        }

        // Glowing life on a rock: violet and cyan polyps, a violet sea fan on top.
        static void DressRock(CourseObstacle ob, Mesh rock, int seed, int dots, float scale)
        {
            GlowPart(ob.visual, "Polyps", SurfaceDots("DenDots" + seed, rock, dots, 0.03f * scale, 0.065f * scale, seed), VioletCoral, Vector3.zero);
            GlowPart(ob.visual, "Polyps Cyan", SurfaceDots("DenDotsC" + seed, rock, dots / 2 + 1, 0.025f * scale, 0.05f * scale, seed + 7), CyanPolyp, Vector3.zero);
            Template(Piece.CoralFan);
            Mesh fan = Cached("CoralFan", () => null);
            if (fan == null) return;
            float x = -0.35f * scale, z = 0.15f * scale;
            float top = TopY(rock, x, z, 0.4f * scale);
            MeshRenderer f = Part(ob.visual, "Fan", fan, Stone("DenFan", new Color(0.5f, 0.18f, 0.55f), NoAccent, new Color(0.09f, 0.02f, 0.1f)), Stone("DenFanRock", new Color(0.2f, 0.17f, 0.26f), NoAccent));
            f.transform.localPosition = new Vector3(x, top - 0.12f * scale, z);
            f.transform.localRotation = Quaternion.Euler(0f, 25f + seed % 40, 0f);
            f.transform.localScale = Vector3.one * 0.55f * scale;
            Mesh tips = Cached("FanTips", () => null);
            if (tips != null) GlowPart(f.transform, "Tips", tips, Lamp("DenFanTip", new Color(0.9f, 0.5f, 1f), new Color(1.8f, 0.6f, 2.2f)), Vector3.zero);
        }

        // An octopus den on the boat's side of a rock: a dark mouth ringed with stones and a midden of
        // shells. In some copies (extras) the octopus is home: its head in the mouth glaring at the boat,
        // two arms spilling out over the stones.
        static void DressDen(CourseObstacle ob, Mesh rock, int seed, float x, float y, float scale)
        {
            float front = FrontZ(rock, x, y, 0.4f * scale);
            GameObject den = Child(ob.visual, "Den");
            den.transform.localPosition = new Vector3(x, y, front);

            Mesh hole = Cached("DenMouth", () =>
            {
                var mb = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 80f };
                ProcMesh.Icosphere(mb, 0, Vector3.zero, 0.5f, 2, 19, 0.15f, new Vector3(1f, 0.78f, 0.5f));
                return mb.ToMesh("Den Mouth");
            });
            MeshRenderer h = Part(den.transform, "Mouth", hole, DenDark);
            h.transform.localPosition = new Vector3(0f, 0f, 0.14f * scale);
            h.transform.localScale = Vector3.one * scale * 1.35f;

            // the lip: stones in an arch round the top and sides of the mouth
            Mesh stone = Cached("DenStone", () => ProcMesh.Rock(7391, 0.2f, 0.45f, new Vector3(1.2f, 0.9f, 1f), 2));
            var rng = new System.Random(seed);
            for (int i = 0; i < 7; i++)
            {
                float a = Mathf.Lerp(-15f, 195f, i / 6f) * Mathf.Deg2Rad;
                MeshRenderer st = Part(den.transform, "Lip " + i, stone, DenLip);
                st.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.72f, Mathf.Sin(a) * 0.56f, 0.06f) * scale;
                st.transform.localRotation = Quaternion.Euler(R(rng, 0f, 360f), R(rng, 0f, 360f), 0f);
                st.transform.localScale = Vector3.one * scale * R(rng, 0.55f, 0.85f);
            }
            // the midden: empty shells and pale pebbles below the mouth
            Mesh shell = Cached("ArgonautShell", ArgonautShell);
            for (int i = 0; i < 6; i++)
            {
                float sx = R(rng, -0.45f, 0.45f) * scale, sy = R(rng, -0.42f, -0.3f) * scale;
                MeshRenderer sh = Part(den.transform, "Shell " + i, shell, ShellIvory);
                sh.transform.localPosition = new Vector3(sx, sy, R(rng, -0.12f, -0.04f) * scale);
                sh.transform.localRotation = Quaternion.Euler(R(rng, -60f, 60f), R(rng, 0f, 360f), R(rng, -90f, 90f));
                sh.transform.localScale = Vector3.one * scale * R(rng, 0.1f, 0.16f);
            }

            // the octopus at home, lit from behind by a deep ember glow in the den
            GameObject home = Child(den.transform, "Octopus");
            Mesh glow = Cached("DenGlow", () =>
            {
                var mb = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 80f };
                ProcMesh.Icosphere(mb, 0, Vector3.zero, 0.3f, 1, 23, 0.1f, new Vector3(1.1f, 0.8f, 0.4f));
                return mb.ToMesh("Den Glow");
            });
            GlowPart(home.transform, "Ember", glow, Lamp("DenEmber", new Color(0.6f, 0.1f, 0.06f), new Color(1.4f, 0.22f, 0.08f)), new Vector3(0f, -0.05f, 0.3f) * scale).transform.localScale = Vector3.one * scale;
            OctopusKit.Spec spec = OctopusKit.SmallSpec("Den Octopus", 0.72f * scale, OctopusKit.CourseArm, seed);
            Renderer[] eyes;
            Transform head = OctopusKit.BuildHead(spec, home.transform, out eyes);
            head.localPosition = new Vector3(0f, -0.2f * scale, -0.02f * scale);
            head.localRotation = Quaternion.Euler(-12f, 180f, 0f);
            DenEyes watch = home.AddComponent<DenEyes>();
            watch.head = head; watch.renderers = eyes; watch.pupil = 0.12f;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                CourseArm(home.transform, "Arm " + i, new Vector3(s * 0.16f, -0.3f, -0.1f) * scale, new Vector3(s * 0.85f, -0.1f, -0.5f).normalized, Vector3.down,
                          1.5f * scale, 0.1f * scale, 16, 7, 0.45f, seed * 3 + i, ArmPose(0.75f, -5f, 0.35f, 0.25f));
            }
            ArmPiece arms = ob.gameObject.AddComponent<ArmPiece>();
            arms.ob = ob; arms.role = ArmPiece.Role.Sway;
            arms.rigs = home.GetComponentsInChildren<TentacleRig>(true);
            arms.rest = new TentacleRig.Pose[arms.rigs.Length];
            for (int i = 0; i < arms.rigs.Length; i++) arms.rest[i] = arms.rigs[i].pose;
            ob.extras = new[] { home };
            ob.extraChance = 0.45f;
        }

        // ---- pieces ----

        static GameObject BuildDenRock()
        {
            CourseObstacle ob = Begin("Den Rock", 1.25f, 0f, -0.25f, 0.2f, 0.02f, false, 0.25f);
            Mesh rock = Cached("DenRock", () => ProcMesh.Rock(7311, 1.05f, 0.4f, new Vector3(1.2f, 1.05f, 1.05f), 3));
            Part(ob.visual, "Mesh", rock, DenStone);
            DressRock(ob, rock, 53, 14, 0.75f);
            DressDen(ob, rock, 53, 0.05f, 0.55f, 0.62f);
            ob.sizeJitter = 0.12f;
            Sphere(ob.gameObject, 1.2f, new Vector3(0f, 0.3f, 0f));
            return ob.gameObject;
        }

        // An argonaut: a little octopus riding in its paper-white egg-case shell, arms spread over it.
        static GameObject BuildArgonaut()
        {
            CourseObstacle ob = Begin("Argonaut", 0.9f, 0f, -0.15f, 1f, 0.08f, true, 0.15f);
            ob.stands = true;
            // turned three-quarters on to the boat, so its ribbed keel shows as well as its face
            Transform body = Child(ob.visual, "Body").transform;
            body.localRotation = Quaternion.Euler(0f, -40f, 0f);
            Mesh shell = Cached("ArgonautShell", ArgonautShell);
            MeshRenderer sr = Part(body, "Shell", shell, ShellIvory);
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // The octopus sits in the shell's mouth (at the top, opening toward -X) and looks out toward the boat.
            Vector3 mouth = ArgonautMouth;
            Material skin = OctopusKit.MaterialFor(OctopusKit.Argonaut);
            OctopusKit.Spec spec = OctopusKit.SmallSpec("Argonaut", 0.36f, OctopusKit.Argonaut, 61);
            Renderer[] eyes;
            Transform head = OctopusKit.BuildHead(spec, body, out eyes);
            head.localPosition = mouth + new Vector3(-0.08f, -0.08f, -0.02f);
            head.localRotation = Quaternion.LookRotation(new Vector3(-0.9f, 0.05f, -0.4f), Vector3.up);
            DenEyes watch = head.gameObject.AddComponent<DenEyes>();
            watch.head = head; watch.renderers = eyes; watch.pupil = 0.55f;
            // Two broad arms laid over the shell's face, two curling out of the mouth.
            Vector3 crown = head.localPosition;
            var rigs = new TentacleRig[4];
            rigs[0] = CourseArm(body, "Arm 0", crown + new Vector3(0.02f, 0f, -0.06f), new Vector3(0.35f, -0.75f, -0.25f).normalized, new Vector3(0f, 0f, 1f),
                                0.75f, 0.05f, 14, 6, 0f, 901, ArmPose(0.9f, 4f, 0.15f, 0.1f), skin);
            rigs[1] = CourseArm(body, "Arm 1", crown + new Vector3(-0.04f, -0.02f, -0.06f), new Vector3(-0.2f, -0.9f, -0.2f).normalized, new Vector3(0.6f, 0f, 0.8f).normalized,
                                0.7f, 0.05f, 14, 6, 0f, 902, ArmPose(0.7f, 4f, 0.15f, 0.1f), skin);
            rigs[2] = CourseArm(body, "Arm 2", crown + new Vector3(-0.06f, 0.02f, 0.02f), new Vector3(-0.8f, 0.3f, -0.2f).normalized, Vector3.down,
                                0.5f, 0.04f, 12, 6, 0f, 903, ArmPose(1.6f, 6f, 0.4f, 0.3f), skin);
            rigs[3] = CourseArm(body, "Arm 3", crown + new Vector3(-0.06f, 0.02f, 0.06f), new Vector3(-0.7f, 0.5f, 0.3f).normalized, Vector3.down,
                                0.45f, 0.04f, 12, 6, 0f, 904, ArmPose(1.8f, 6f, 0.4f, 0.3f), skin);
            Arms(ob, ArmPiece.Role.Sway, rigs);
            Sphere(ob.gameObject, 0.85f, new Vector3(0f, 0.4f, 0f));
            return ob.gameObject;
        }

        // The shell: a laterally flattened tube swept round a log spiral in the XY plane. Ribs run across
        // its sides and end in two rows of dark-tipped knobs along the keel; the mouth flares at the top.
        const float ArgoTurns = 1.25f, ArgoGrowth = 0.24f, ArgoSize = 0.58f, ArgoLift = 0.42f;

        static Vector3 ArgonautMouth
        {
            get
            {
                float th = ArgoTurns * Mathf.PI * 2f;
                return new Vector3(Mathf.Cos(th) * ArgoSize, Mathf.Sin(th) * ArgoSize + ArgoLift, 0f);
            }
        }

        static Mesh ArgonautShell()
        {
            const int steps = 84, around = 18;
            float th1 = ArgoTurns * Mathf.PI * 2f, th0 = 0.5f;
            float k = ArgoSize / Mathf.Exp(ArgoGrowth * th1);
            var mb = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 70f };
            Vector3 Centre(float th) { float rho = k * Mathf.Exp(ArgoGrowth * th); return new Vector3(Mathf.Cos(th) * rho, Mathf.Sin(th) * rho + ArgoLift, 0f); }
            Vector3 P(int i, int j, out float accent)
            {
                float t = i / (float)steps;
                float th = Mathf.Lerp(th0, th1, t);
                float rho = k * Mathf.Exp(ArgoGrowth * th);
                Vector3 radial = new Vector3(Mathf.Cos(th), Mathf.Sin(th), 0f);
                float a = (j / (float)around - 0.5f) * Mathf.PI * 2f;          // 0 = the keel, outermost
                float r = rho * 0.56f * (1f + 0.12f * Mathf.SmoothStep(0f, 1f, (t - 0.9f) / 0.1f));   // the mouth flares
                // ribs across the sides, and the keel's two rows of knobs where they end
                float rib = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(th * 14f), 2f);
                float keelRows = Mathf.Exp(-Mathf.Pow((Mathf.Abs(a) - 0.42f) / 0.16f, 2f));
                float knob = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(th * 14f), 6f) * keelRows;
                float side = Mathf.Clamp01(Mathf.Abs(Mathf.Sin(a)) * 1.4f);
                float bump = 1f + 0.14f * rib * side + 0.24f * knob - 0.06f * Mathf.Exp(-a * a / 0.03f);   // a shallow groove along the keel
                accent = Mathf.Clamp01(knob * 1.4f + (1f - rib) * side * 0.35f + Mathf.SmoothStep(1f, 0f, (th - th0) / 3f) * 0.8f);
                return Centre(th) + (radial * Mathf.Cos(a) * r + Vector3.forward * Mathf.Sin(a) * r * 0.82f) * bump;
            }
            for (int i = 0; i < steps; i++)
                for (int j = 0; j < around; j++)
                {
                    float a0, a1, a2, a3;
                    Vector3 p00 = P(i, j, out a0), p10 = P(i + 1, j, out a1), p11 = P(i + 1, j + 1, out a2), p01 = P(i, j + 1, out a3);
                    float th = Mathf.Lerp(th0, th1, (i + 0.5f) / steps);
                    Vector3 outward = (p00 + p11) * 0.5f - Centre(th);
                    mb.Accent = (a0 + a1 + a2 + a3) * 0.25f;
                    mb.Quad(0, p00, p10, p11, p01, outward);
                }
            // the mouth, closed off in shadow (the octopus sits in it)
            mb.Accent = 1f;
            Vector3 mouthC = Centre(th1), mouthN = new Vector3(-Mathf.Sin(th1), Mathf.Cos(th1), 0f);
            for (int j = 0; j < around; j++)
            {
                float u0, u1;
                mb.Triangle(0, mouthC, P(steps, j, out u0), P(steps, j + 1, out u1), mouthN);
            }
            mb.Accent = 0.8f;
            Vector3 apex = Centre(th0);
            for (int j = 0; j < around; j++)
            {
                float u0, u1;
                mb.Triangle(0, apex, P(0, j, out u0), P(0, j + 1, out u1), new Vector3(-Mathf.Sin(th0), Mathf.Cos(th0), 0f) * -1f);
            }
            return mb.ToMesh("Argonaut Shell");
        }

        // An arm tip standing out of the water, swaying, its suckers lit toward the boat.
        static GameObject BuildArmTip()
        {
            CourseObstacle ob = Begin("Arm Tip", 0.8f, 0f, -0.4f, 0.2f, 0.02f, false, 0.25f);
            ob.stands = true;
            TentacleRig rig = KrakenArm(ob.visual, "Arm", new Vector3(0f, -1.3f, 0f), Vector3.up, Vector3.back,
                                        4.6f, 0.4f, 22, 9, 0.45f, 300, ArmPose(0.25f, 6.5f, 0.35f, 0.2f));
            ArmPiece piece = Arms(ob, ArmPiece.Role.Sway, rig);
            ArmReach reach = ob.gameObject.AddComponent<ArmReach>();
            reach.ob = ob; reach.rig = rig;
            piece.reachBy = reach;
            CapsuleCollider c = Child(ob.transform, "Stand").AddComponent<CapsuleCollider>();
            c.direction = 1; c.radius = 0.72f; c.height = 3.6f; c.center = new Vector3(0f, 1.1f, 0f); c.isTrigger = true;
            return ob.gameObject;
        }

        // The classic kraken picture: a sunken hull with an arm arched over it, two more feeling along it.
        static GameObject BuildWrappedHull()
        {
            CourseObstacle ob = Begin("Wrapped Hull", 4.1f, 4.1f, -0.55f, 0.25f, 0.03f, false, 0.2f);
            Template(Piece.Hull);
            Mesh hull = Cached("Hull", () => null);
            if (hull != null) Part(ob.visual, "Mesh", hull, WreckWood, Solid("HullInside", barkSrc, new Color(0.17f, 0.12f, 0.1f), NoAccent));
            // One arm rises off the stern and arches the length of the hull; a smaller one hooks over the bow.
            TentacleRig a = KrakenArm(ob.visual, "Arm A", new Vector3(-3.3f, -0.5f, 0.35f), Vector3.up, Vector3.right,
                                      7.4f, 0.44f, 26, 9, 0.45f, 310, ArmPose(2.9f, 3f, 0.12f, 0.06f));
            TentacleRig b = KrakenArm(ob.visual, "Arm B", new Vector3(3.4f, -0.6f, -0.45f), Vector3.up, Vector3.left,
                                      5f, 0.32f, 22, 8, 0.45f, 311, ArmPose(2.4f, 4f, 0.15f, 0.08f));
            Arms(ob, ArmPiece.Role.Sway, a, b);
            Box(ob.gameObject, new Vector3(-0.1f, 0.35f, 0f), new Vector3(8.2f, 1.6f, 2.8f));
            return ob.gameObject;
        }

        // A tall arm, hooked at the top, that slams down across the lane (it falls along its +X).
        static GameObject BuildArm()
        {
            CourseObstacle ob = Begin("Arm", 0.8f, 0f, -0.45f, 0.2f, 0.02f, false, 0.25f);
            ob.stands = true;
            ob.fallLength = FallLength(Piece.Arm);
            ob.aimsAtBoat = true;
            TentacleRig rig = KrakenArm(ob.visual, "Arm", new Vector3(0f, -1f, 0f), Vector3.up, Vector3.right,
                                        7.4f, 0.52f, 30, 10, 0.45f, 320, ArmPose(0.35f, 6f, 0.3f, 0.15f));
            Arms(ob, ArmPiece.Role.Topple, rig);
            CapsuleCollider stand = Child(ob.transform, "Stand").AddComponent<CapsuleCollider>();
            stand.direction = 1; stand.radius = 0.78f; stand.height = 5.6f; stand.center = new Vector3(0f, 2.4f, 0f); stand.isTrigger = true;
            BoxCollider fallen = Child(ob.transform, "Fallen").AddComponent<BoxCollider>();
            fallen.center = new Vector3(ob.fallLength * 0.5f, 0.35f, 0f); fallen.size = new Vector3(ob.fallLength, 1.2f, 1.3f); fallen.isTrigger = true; fallen.enabled = false;
            ob.standCollider = stand; ob.fallenCollider = fallen;
            return ob.gameObject;
        }

        // Two arms lying on the water from a sunken knot, turning like a turnstile.
        static GameObject BuildSweepArm()
        {
            CourseObstacle ob = Begin("Sweep Arm", 3.2f, 3.2f, -0.25f, 0.25f, 0.02f, false, 0.2f);
            ob.stands = true;
            Mesh knot = Cached("ArmKnot", () => ProcMesh.Rock(7333, 0.75f, 0.3f, new Vector3(1.2f, 0.5f, 1.1f), 2));
            MeshRenderer kr = Part(ob.visual, "Knot", knot, ArmKnotSkin);
            kr.transform.localPosition = Vector3.up * 0.2f;
            var rigs = new TentacleRig[2];
            for (int i = 0; i < 2; i++)
            {
                Vector3 dir = i == 0 ? Vector3.right : Vector3.left;
                rigs[i] = KrakenArm(ob.visual, "Arm " + i, dir * 0.45f + Vector3.up * 0.4f, (dir + Vector3.up * 0.04f).normalized, Vector3.down,
                                    3.05f, 0.36f, 18, 9, 0.45f, 330 + i, ArmPose(-0.05f, -5f, 0.12f, 0.1f));
            }
            Arms(ob, ArmPiece.Role.Spin, rigs);
            Box(ob.gameObject, new Vector3(0f, 0.2f, 0f), new Vector3(6.4f, 1.0f, 1.0f));
            return ob.gameObject;
        }

        static Material ArmKnotSkin { get { return Stone("ArmKnot", new Color(0.24f, 0.03f, 0.04f), new Color(0.45f, 0.08f, 0.08f), new Color(0.06f, 0f, 0.01f)); } }

        // Two arms from den rocks either side of a channel: raised apart, they snap shut across it.
        static GameObject BuildGraspArms()
        {
            CourseObstacle ob = Begin("Grasp Arms", 3.4f, 3.4f, -0.35f, 0.2f, 0.02f, false, 0.2f);
            ob.stands = true;
            Mesh rock = Cached("GraspRock", () => ProcMesh.Rock(7351, 0.8f, 0.4f, new Vector3(1f, 1.1f, 1f), 2));
            var rigs = new TentacleRig[2];
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                MeshRenderer r = Part(ob.visual, "Rock " + i, rock, DenStone);
                r.transform.localPosition = new Vector3(s * 3.1f, -0.1f, 0f);
                rigs[i] = KrakenArm(ob.visual, "Arm " + i, new Vector3(s * 2.75f, 0.15f, 0f), new Vector3(-s, 0f, 0f), Vector3.down,
                                    3.15f, 0.38f, 20, 9, 0.45f, 340 + i, ArmPose(0.1f, 3f, 0.15f, 0.1f));
            }
            ArmPiece a = Arms(ob, ArmPiece.Role.Grasp, rigs);
            a.mounts = new[] { rigs[0].transform.parent, rigs[1].transform.parent };
            GameObject beam = Child(ob.visual, "Grip");
            beam.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            BoxCollider bc = beam.AddComponent<BoxCollider>();
            bc.size = new Vector3(5.3f, 1.6f, 1.0f); bc.isTrigger = true;
            ob.beam = beam.transform;
            ob.beamCollider = bc;
            Sphere(ob.gameObject, 0.7f, new Vector3(-3.1f, 0.5f, 0f));
            Sphere(ob.gameObject, 0.7f, new Vector3(3.1f, 0.5f, 0f));
            return ob.gameObject;
        }

        // Two great arms rising either side of the way and crossing overhead. Only their bases are solid.
        static GameObject BuildArmArch()
        {
            CourseObstacle ob = Begin("Arm Arch", 4.4f, 4.4f, -0.45f, 0.15f, 0.015f, false, 0.25f);
            ob.stands = true;
            Mesh rock = Cached("GraspRock", () => ProcMesh.Rock(7351, 0.8f, 0.4f, new Vector3(1f, 1.1f, 1f), 2));
            var rigs = new TentacleRig[2];
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                MeshRenderer r = Part(ob.visual, "Rock " + i, rock, DenStone);
                r.transform.localPosition = new Vector3(s * 3.7f, -0.2f, 0f);
                r.transform.localScale = Vector3.one * 1.2f;
                rigs[i] = KrakenArm(ob.visual, "Arm " + i, new Vector3(s * 3.6f, -0.6f, s * 0.25f), Vector3.up, new Vector3(-s, 0f, 0f),
                                    10.5f, 0.6f, 32, 11, 0.45f, 350 + i, ArmPose(1.75f, 4f, 0.12f, 0.06f));
            }
            Arms(ob, ArmPiece.Role.Sway, rigs);
            Sphere(ob.gameObject, 0.85f, new Vector3(-3.6f, 0.6f, 0f));
            Sphere(ob.gameObject, 0.85f, new Vector3(3.6f, 0.6f, 0f));
            return ob.gameObject;
        }
    }
}
