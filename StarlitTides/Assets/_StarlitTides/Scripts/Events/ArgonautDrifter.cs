// ArgonautDrifter: one argonaut of the Argonaut Drift sea event (KrakenHollowEvents.cs).
//
// Argonauts are small octopuses that ride in a paper-thin shell; on calm nights they come up to the
// surface. This one is the course piece's look (ObstacleKit's Argonaut) with nothing solid about it:
//   Carry  it holds a pearl of light (a real orb) in its shell's mouth and drifts with it; when the
//          pearl is taken it slips under.
//   Ride   it swims alongside the boat for a while, then hands its pearl over just ahead and dives.
// Pooled; the event clears every one when it ends.

using UnityEngine;

namespace StarlitTides
{
    public class ArgonautDrifter : MonoBehaviour
    {
        enum Mode { Carry, Ride, Sink }

        Mode mode;
        Orb pearl;
        Vector3 offset;
        float side, rideLeft, sinkLeft, phase, depth, drift, pearlSpawn;
        bool arrived;

        static GameObject template;

        static float Water(Vector3 p) { return OceanController.Instance != null ? OceanController.Instance.GetWaterHeight(p) : 0f; }
        static float Tide { get { return SeaEventDirector.Tide; } }

        /// <summary>The pooled template: the course argonaut with its behaviour and colliders taken off.</summary>
        public static GameObject Template()
        {
            if (template != null) return template;
            GameObject course = ObstacleKit.Template(Piece.Argonaut);
            if (course == null) return null;
            var root = new GameObject("Argonaut Templates");
            root.SetActive(false);
            GameObject go = Instantiate(course, root.transform);
            go.name = "Event Argonaut";
            foreach (ArmPiece a in go.GetComponentsInChildren<ArmPiece>(true)) DestroyImmediate(a);
            foreach (Obstacle o in go.GetComponentsInChildren<Obstacle>(true)) DestroyImmediate(o);
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
            go.AddComponent<ArgonautDrifter>();
            go.transform.localScale = Vector3.one * 0.8f;
            go.SetActive(false);   // the pool activates each copy once it is placed
            template = go;
            return template;
        }

        public static ArgonautDrifter Spawn(Vector3 p)
        {
            GameObject t = Template();
            if (t == null) return null;
            GameObject go = PoolManager.Spawn(t, p, Quaternion.Euler(0f, 180f, 0f));
            return go != null ? go.GetComponent<ArgonautDrifter>() : null;
        }

        void OnEnable()
        {
            phase = Random.Range(0f, 10f);
            depth = 0f;
            arrived = false;
        }

        /// <summary>Holds 'orb' in its shell and drifts with it, carrying it sideways at 'drift' m/s.</summary>
        public void Carry(Orb orb, float drift)
        {
            mode = Mode.Carry;
            pearl = orb;
            pearlSpawn = orb.SpawnTime;   // a pooled orb taken and reused elsewhere is no longer ours
            this.drift = drift;
            offset = new Vector3(0.25f, 0f, 0.15f);
        }

        /// <summary>Swims up beside the boat (side -1/+1) and keeps it company for 'seconds'.</summary>
        public void Ride(float side, float seconds)
        {
            mode = Mode.Ride;
            pearl = null;
            this.side = side;
            rideLeft = seconds;
        }

        public void Sink()
        {
            if (mode == Mode.Sink) return;
            mode = Mode.Sink;
            sinkLeft = 1.6f;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Vector3 p = transform.position;
            BoatController boat = BoatController.Instance;
            switch (mode)
            {
                case Mode.Carry:
                    if (pearl == null || !pearl.isActiveAndEnabled || pearl.SpawnTime != pearlSpawn) { pearl = null; Sink(); break; }
                    if (drift != 0f && Mathf.Abs(pearl.transform.position.x) < SeaEventDirector.OrbLane)
                        pearl.transform.position += new Vector3(drift * dt, 0f, 0f);
                    Vector3 o = pearl.transform.position;
                    p = new Vector3(o.x + offset.x, p.y, o.z + offset.z);
                    // Sways gently on the swell, turning a little as it goes.
                    transform.rotation = Quaternion.Euler(0f, 180f + 18f * Mathf.Sin(Time.time * 0.6f + phase), 4f * Mathf.Sin(Time.time * 1.3f + phase));
                    break;
                case Mode.Ride:
                {
                    if (boat == null) { Sink(); break; }
                    // Swims in from ahead, then holds just off the bow, bobbing, before it hands over its pearl.
                    Vector3 b = boat.transform.position;
                    Vector3 want = new Vector3(b.x + side * (2.4f + 0.3f * Mathf.Sin(Time.time * 0.9f + phase)), p.y, b.z + 1.5f + 0.6f * Mathf.Sin(Time.time * 0.7f + phase));
                    float speed = arrived ? 9f : Tide + 4f;
                    p = Vector3.MoveTowards(p, want, speed * dt);
                    if ((p - want).sqrMagnitude < 1f) arrived = true;
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, side > 0f ? 140f : 220f, 0f), 1f - Mathf.Exp(-3f * dt));
                    if (arrived) rideLeft -= dt;
                    if (rideLeft <= 0f)
                    {
                        SeaEventDirector d = SeaEventDirector.Instance;
                        if (d != null)
                        {
                            Orb gift = d.SpawnOrb(new Vector3(b.x, 0f, b.z + 6f), 1.4f);
                            if (gift != null) SeaEventDirector.Burst(p + Vector3.up * 0.5f);
                        }
                        Sink();
                    }
                    break;
                }
                case Mode.Sink:
                    sinkLeft -= dt;
                    p.z -= Tide * dt;
                    depth += 0.7f * dt;
                    if (sinkLeft <= 0f) { PoolManager.Despawn(gameObject); return; }
                    break;
            }
            p.y = Water(p) - 0.12f - depth;
            transform.position = p;
            if (p.z < -30f) PoolManager.Despawn(gameObject);
        }
    }
}
