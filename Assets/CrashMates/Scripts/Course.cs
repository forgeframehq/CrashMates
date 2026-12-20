using System.Collections.Generic;
using UnityEngine;

namespace CrashMates
{
    /// <summary>
    /// A course built from boxes in code, out of modular sections that all share one joint: full
    /// course width W, a flat deck at the cursor height, facing +Z. Any section can follow any other;
    /// one that changes height (steps, wall) reports its new deck height as exitY.
    /// Build() is the handcrafted first course; Build(layout) assembles any list; QuickChaos(seed)
    /// assembles a random one. Checkpoints, hints, finish and kill height all come from the sections.
    /// </summary>
    public class Course : MonoBehaviour
    {
        public enum SectionKind { Start, Steps, Gap, Wall, MonkeyBars, Lever, Tiles, Beam, Sweeper, Finish }

        public class Section
        {
            public SectionKind kind;
            public float z0, z1;          // where it starts and ends along the course
            public float entryY, exitY;   // deck height at its start and at its end
            /// <summary>The obstacle itself: gap edges, wall face, pit edges, beam ends, lever / sweeper pivot.</summary>
            public float keyZ0, keyZ1;
            public Transform mover;       // sweeper hub (rotates about +Y; the arm points along its +X)
            public float moverLength;     // sweeper arm length
            public bool open = true;      // lever sections: has the gate opened?
            internal HingeJoint lever;
            internal Vector3 leverPos;
            internal Quaternion leverRot;
            internal Transform gate;
            internal Vector3 gateClosed;
            internal float gateT;
            internal float angle;
        }

        public class Checkpoint
        {
            public string name;
            public float z;              // passed when the pelvis crosses this z...
            public float minY;           // ...while above this height
            public Vector3 spawn;
            public Renderer flag, flag2;
            public bool reached;
        }

        public class Hint
        {
            public float fromZ, toZ;
            public string text;
        }

        public static readonly SectionKind[] FirstCourse =
        {
            SectionKind.Start, SectionKind.Steps, SectionKind.Gap, SectionKind.Wall, SectionKind.MonkeyBars,
            SectionKind.Lever, SectionKind.Tiles, SectionKind.Beam, SectionKind.Sweeper, SectionKind.Finish,
        };

        /// <summary>Sections a random course draws its middle from.</summary>
        public static readonly SectionKind[] Middle =
        {
            SectionKind.Steps, SectionKind.Gap, SectionKind.Wall, SectionKind.MonkeyBars,
            SectionKind.Lever, SectionKind.Tiles, SectionKind.Beam, SectionKind.Sweeper,
        };

        public readonly List<Section> sections = new List<Section>();
        public readonly List<Checkpoint> checkpoints = new List<Checkpoint>();
        public readonly List<Hint> hints = new List<Hint>();
        public float finishZ;
        public float finishMinY;
        public float killY = -4f;
        public Vector3 StartSpawn => checkpoints[0].spawn;

        /// <summary>True once every lever gate on the course is open.</summary>
        public bool GateOpen { get { foreach (var s in sections) if (!s.open) return false; return true; } }
        public System.Action OnGateOpened;

        public const float W = 3.2f;          // course width
        public const float BeamWidth = 0.4f;
        public const float SweeperSpeed = 45f; // degrees per second

        PhysicsMaterial grip;
        float z, y;                            // the build cursor

        // ---------------------------------------------------------------- building

        public static Course Build()
        {
            // Test hook (Editor only): a file "chaos.seed" holding a number, next to Assets, builds that
            // Quick Chaos course instead, so the bot can be tried on random layouts.
            if (Application.isEditor)
            {
                string f = System.IO.Path.Combine(Application.dataPath, "..", "chaos.seed");
                if (System.IO.File.Exists(f) && int.TryParse(System.IO.File.ReadAllText(f).Trim(), out int seed)) return QuickChaos(seed);
            }
            return Build(FirstCourse);
        }

        public static Course Build(IList<SectionKind> layout)
        {
            var go = new GameObject("Course");
            var c = go.AddComponent<Course>();
            c.Make(layout);
            // Pieces are scaled after their colliders are added; without a sync, collider.bounds still
            // reports the old 1 m cube until the next physics step, so anything that reads bounds right
            // after building (Dress: chevrons, stripes, skirts, piers) skips every deck.
            Physics.SyncTransforms();
            return c;
        }

        /// <summary>Start + five random middle sections (never the same twice in a row) + Finish.</summary>
        public static Course QuickChaos(int seed) => Build(ChaosLayout(seed, 5));

        public static List<SectionKind> ChaosLayout(int seed, int count)
        {
            var rng = new System.Random(seed);
            var layout = new List<SectionKind> { SectionKind.Start };
            var last = SectionKind.Start;
            for (int i = 0; i < count; i++)
            {
                SectionKind k;
                do k = Middle[rng.Next(Middle.Length)]; while (k == last);
                layout.Add(k);
                last = k;
            }
            layout.Add(SectionKind.Finish);
            return layout;
        }

        void Make(IList<SectionKind> layout)
        {
            grip = new PhysicsMaterial("Floor") { dynamicFriction = 0.8f, staticFriction = 0.9f };
            z = 0f; y = 0f;
            float minY = 0f;
            foreach (var kind in layout)
            {
                var s = new Section { kind = kind, z0 = z, entryY = y };
                switch (kind)
                {
                    case SectionKind.Start: BuildStart(s); break;
                    case SectionKind.Steps: BuildSteps(s); break;
                    case SectionKind.Gap: BuildGap(s); break;
                    case SectionKind.Wall: BuildWall(s); break;
                    case SectionKind.MonkeyBars: BuildMonkeyBars(s); break;
                    case SectionKind.Lever: BuildLever(s); break;
                    case SectionKind.Tiles: BuildTiles(s); break;
                    case SectionKind.Beam: BuildBeam(s); break;
                    case SectionKind.Sweeper: BuildSweeper(s); break;
                    case SectionKind.Finish: BuildFinish(s); break;
                }
                s.z1 = z;
                s.exitY = y;
                sections.Add(s);
                minY = Mathf.Min(minY, y);
            }
            if (checkpoints.Count == 0) AddCheckpoint(0f, -1f, new Vector3(0, 0f, 2f));
            if (finishZ <= 0f) { finishZ = z; finishMinY = y - 0.4f; }
            killY = minY - 4f;

            // Scenery: a distant floor so pits don't look like the void.
            Look.Box(transform, "DeepFloor", new Vector3(0, minY - 9f, z / 2f), new Vector3(60f, 1f, z + 60f), new Color(0.30f, 0.40f, 0.50f));
        }

        void BuildStart(Section s)
        {
            Floor("Start", y, z, 10f, Look.Ground);
            AddCheckpoint(-1f, -1f, new Vector3(0, y, z + 2f), "Start");
            Look.Box(transform, "StartLine", new Vector3(0, y + 0.005f, z + 3.2f), new Vector3(W, 0.01f, 0.15f), Look.White);
            AddHint(s, z - 5f, z + 9.5f, H("Press STEP when your slider is in the green gap. Take turns: left, right, left...", "Flick your stick to swing your leg, let go to plant it. Take turns: left, right, left..."));
            s.keyZ0 = s.keyZ1 = z + 3.2f;
            z += 10f;
        }

        void BuildSteps(Section s)
        {
            // Three gentle steps up to +0.36 m (0.12 m rise each: easy for new players).
            const float rise = 0.12f;
            for (int i = 0; i < 3; i++)
            {
                Floor("Step" + (i + 1), y + rise * (i + 1), z + 1.5f * i, 1.5f, i % 2 == 0 ? Look.GroundAlt : Look.Ground);
                // Invisible ramp over each riser so a quick walker's toes don't catch the edge and trip.
                const float rampLen = 0.45f;
                float a = Mathf.Atan2(rise, rampLen) * Mathf.Rad2Deg;
                var ramp = new GameObject("StepRamp" + (i + 1));
                ramp.transform.SetParent(transform, false);
                ramp.transform.position = new Vector3(0f, y + rise * i + rise * 0.5f - 0.03f, z + 1.5f * i - rampLen * 0.5f);
                ramp.transform.rotation = Quaternion.Euler(-a, 0f, 0f);
                ramp.transform.localScale = new Vector3(W, 0.06f, Mathf.Sqrt(rampLen * rampLen + rise * rise));
                ramp.AddComponent<BoxCollider>().sharedMaterial = grip;
            }
            AddHint(s, z - 0.5f, z + 4.5f, H("Little steps up! Keep the rhythm going.", "Steps: lift your knee a little higher."));
            s.keyZ0 = z; s.keyZ1 = z + 4.5f;
            z += 4.5f;
            y += rise * 3f;
        }

        void BuildGap(Section s)
        {
            // 1.2 m jump gap with a 3.5 m run-up.
            Floor("PreGap", y, z, 3.5f, Look.Ground);
            float g0 = z + 3.5f, g1 = g0 + 1.2f;
            Hazard(g0, g1, y);
            Floor("PostGap", y, g1, 3f, Look.GroundAlt);
            AddCheckpoint(g1 + 1.3f, y - 0.4f, new Vector3(0, y, g1 + 1.8f));
            AddHint(s, z + 1f, g1 + 0.3f, H("Gap! One of you presses JUMP, the other hits their JUMP bar in the gap.", "Gap! Both press JUMP at the same moment for a big jump."));
            s.keyZ0 = g0; s.keyZ1 = g1;
            z = g1 + 3f;
        }

        void BuildWall(Section s)
        {
            // 1.6 m climbing wall at the end of a 3.8 m run-up, then a deck on top.
            Floor("PreWall", y, z, 3.8f, Look.Ground);
            float face = z + 3.8f;
            Look.Box(transform, "Wall", new Vector3(0, y + 0.8f, face + 0.25f), new Vector3(W, 1.6f, 0.5f), Look.Wood).GetComponent<Collider>().sharedMaterial = grip;
            y += 1.6f;
            Floor("Upper", y, face, 3.5f, Look.Ground);
            AddCheckpoint(face + 2f, y - 0.4f, new Vector3(0, y, face + 2.5f));
            AddHint(s, z + 0.3f, face + 1.5f, H("Wall! Arms up, hold GRAB on the edge, then hit the circle meter to heave up.", "Wall: reach up, hold GRAB on the top edge, then pull your arm stick DOWN to climb."));
            s.keyZ0 = face; s.keyZ1 = face + 0.5f;
            z = face + 3.5f;
        }

        void BuildMonkeyBars(Section s)
        {
            // Seven bars over a 3.7 m pit, 2.0 m above the deck: reachable from standing, arm straight up.
            Floor("PreBars", y, z, 4.5f, Look.Ground);
            float p0 = z + 4.5f, p1 = p0 + 3.7f;
            float barY = y + 2.0f;
            for (int i = 0; i < 7; i++)
            {
                var bar = Look.Box(transform, "Bar" + (i + 1), new Vector3(0, barY, p0 - 0.1f + 0.6f * i), new Vector3(W - 0.4f, 0.09f, 0.09f), Look.Metal);
                bar.GetComponent<Collider>().sharedMaterial = grip;
            }
            for (int k = -1; k <= 1; k += 2)
            {
                Look.Box(transform, "BarRail", new Vector3(k * (W / 2f - 0.1f), barY + 0.05f, p0 + 1.93f), new Vector3(0.12f, 0.12f, 4.2f), Look.Hazard);
                Look.Box(transform, "BarPostA", new Vector3(k * (W / 2f - 0.1f), (barY + y) / 2f, p0 - 0.15f), new Vector3(0.14f, barY - y, 0.14f), Look.Hazard);
                Look.Box(transform, "BarPostB", new Vector3(k * (W / 2f - 0.1f), (barY + y) / 2f, p1 + 0.3f), new Vector3(0.14f, barY - y, 0.14f), Look.Hazard);
            }
            Hazard(p0, p1, y);
            Floor("Landing", y, p1, 3.3f, Look.GroundAlt);
            AddCheckpoint(p1 + 2.8f, y - 0.4f, new Vector3(0, y, p1 + 3.1f));
            AddHint(s, z + 2f, p1 + 0.6f, H("Monkey bars! Grab a bar, time the swing meter, grab the next one. One hand each!", "Monkey bars: grab a bar, swing with your leg stick, grab the next one. One hand each!"));
            s.keyZ0 = p0; s.keyZ1 = p1;
            z = p1 + 3.3f;
        }

        void BuildLever(Section s)
        {
            // A lever opens the gate at the end of a 5 m deck.
            Floor("LeverDeck", y, z, 5f, Look.Ground);
            var basePos = new Vector3(0, y, z + 2.2f);
            var leverBase = Look.Box(transform, "LeverBase", basePos + new Vector3(0, 0.15f, 0), new Vector3(0.7f, 0.3f, 0.5f), Look.Metal);
            var handle = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            handle.name = "Lever";
            handle.transform.SetParent(transform, false);
            handle.transform.position = basePos + new Vector3(0, 0.3f + 0.6f, 0);
            handle.transform.localScale = new Vector3(0.12f, 0.6f, 0.12f);
            Look.Paint(handle, Look.Go);
            var knob = Look.Prop(handle.transform, PrimitiveType.Sphere, handle.transform.position + Vector3.up * 0.6f, Vector3.one * 0.22f, Look.Go);
            knob.transform.SetParent(handle.transform, true);
            Physics.IgnoreCollision(handle.GetComponent<Collider>(), leverBase.GetComponent<Collider>(), true);
            var rb = handle.AddComponent<Rigidbody>();
            rb.mass = 6f;
            rb.angularDamping = 2f;
            var hinge = handle.AddComponent<HingeJoint>();
            hinge.anchor = new Vector3(0, -1f, 0);   // pivot at the bottom of the handle
            hinge.axis = Vector3.right;              // tips forward / back along the course
            hinge.useLimits = true;
            hinge.limits = new JointLimits { min = -70f, max = 70f };
            hinge.useSpring = true;
            hinge.spring = new JointSpring { spring = 40f, damper = 4f, targetPosition = 0f };

            float gz = z + 4f;
            var gate = Look.Box(transform, "Gate", new Vector3(0, y + 1.5f, gz), new Vector3(W, 3f, 0.3f), Look.Hazard).transform;
            gate.gameObject.AddComponent<Rigidbody>().isKinematic = true;
            for (int k = -1; k <= 1; k += 2)
                Look.Box(transform, "GatePost", new Vector3(k * (W / 2f + 0.15f), y + 2f, gz), new Vector3(0.3f, 4f, 0.5f), Look.Metal);
            s.lever = hinge;
            s.leverPos = handle.transform.position;
            s.leverRot = handle.transform.rotation;
            s.gate = gate;
            s.gateClosed = gate.position;
            s.open = false;
            AddHint(s, z + 0.5f, z + 4.5f, H("Gate's shut! Walk up to the lever and play the arrows to pull it.", "Gate's shut. Grab the lever and pull it (arm stick down) or shove it over."));
            s.keyZ0 = z + 2.2f; s.keyZ1 = gz;
            z += 5f;
        }

        void BuildTiles(Section s)
        {
            // Five wobbly tiles over a 10 m pit, then a short deck.
            for (int i = 0; i < 5; i++) WobblyTile(new Vector3(0, y, z + 1f + 2f * i), i % 2 == 0 ? Look.Wood : Look.GroundAlt);
            Hazard(z, z + 10f, y);
            Floor("PostTiles", y, z + 10f, 3f, Look.Ground);
            AddCheckpoint(z + 11.5f, y - 0.4f, new Vector3(0, y, z + 12f));
            AddHint(s, z - 0.5f, z + 10.5f, "Wobbly! Small steps, stay in the middle.");
            s.keyZ0 = z; s.keyZ1 = z + 10f;
            z += 13f;
        }

        void BuildBeam(Section s)
        {
            // A narrow balance beam, 6 m long, over a pit.
            Floor("PreBeam", y, z, 1f, Look.Ground);
            float b0 = z + 1f, b1 = b0 + 6f;
            var beam = Look.Box(transform, "Beam", new Vector3(0, y - 0.1f, (b0 + b1) / 2f), new Vector3(BeamWidth, 0.2f, b1 - b0 + 0.1f), Look.Wood);
            beam.GetComponent<Collider>().sharedMaterial = grip;
            Hazard(b0, b1, y);
            Floor("PostBeam", y, b1, 3f, Look.GroundAlt);
            AddCheckpoint(b1 + 1.5f, y - 0.4f, new Vector3(0, y, b1 + 2f));
            AddHint(s, z - 0.5f, b1 + 0.5f, H("Balance beam! The gap is narrow here: careful, steady presses.", "Balance beam! Tiny steps, one at a time. Stay in the middle."));
            s.keyZ0 = b0; s.keyZ1 = b1;
            z = b1 + 3f;
        }

        void BuildSweeper(Section s)
        {
            // A low bar sweeping round a post at the left edge: jump it together as it comes at you.
            // It knocks you over rather than out (unless it shoves you off the side).
            Floor("SweeperDeck", y, z, 10f, Look.Ground);
            float pz = z + 5f;
            var pivot = new Vector3(-(W / 2f + 0.5f), y, pz);
            Look.Box(transform, "SweeperPost", pivot + new Vector3(0, 0.6f, 0), new Vector3(0.35f, 1.2f, 0.35f), Look.Metal);
            var hub = new GameObject("SweeperHub").transform;
            hub.SetParent(transform, false);
            hub.position = pivot + new Vector3(0, 0.3f, 0);
            const float L = 4.6f;
            var arm = Look.Box(transform, "SweeperArm", hub.position + new Vector3(L / 2f + 0.2f, 0, 0), new Vector3(L - 0.4f, 0.18f, 0.18f), Look.Hazard);
            arm.transform.SetParent(hub, true);
            var rb = hub.gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            s.mover = hub;
            s.moverLength = L;
            s.angle = 90f;   // start pointing back down the course, off the track
            hub.rotation = Quaternion.Euler(0f, s.angle, 0f);
            AddHint(s, z - 0.5f, z + 9.5f, H("Sweeper! When the bar comes at you, JUMP and hit the JUMP bar together.", "Sweeper! When the bar comes at you, both press JUMP together."));
            s.keyZ0 = s.keyZ1 = pz;
            z += 10f;
        }

        void BuildFinish(Section s)
        {
            Floor("Finish", y, z, 9f, Look.Ground);
            finishZ = z + 5f;
            finishMinY = y - 0.4f;
            for (int i = 0; i < 8; i++)
                Look.Box(transform, "FinishLine", new Vector3(-W / 2f + W / 16f + i * W / 8f, y + 0.005f, finishZ), new Vector3(W / 8f, 0.01f, 0.4f), i % 2 == 0 ? Look.White : Look.DummyDark);
            for (int k = -1; k <= 1; k += 2)
                Look.Box(transform, "ArchPost", new Vector3(k * (W / 2f + 0.2f), y + 1.7f, finishZ), new Vector3(0.25f, 3.4f, 0.25f), Look.White);
            for (int i = 0; i < 10; i++)
                Look.Box(transform, "ArchTop", new Vector3(-W / 2f - 0.2f + i * (W + 0.4f) / 9f, y + 3.5f, finishZ), new Vector3((W + 0.4f) / 10f + 0.02f, 0.35f, 0.3f), i % 2 == 0 ? Look.DummyDark : Look.White);
            AddHint(s, z - 0.5f, z + 14f, "Almost there!");
            s.keyZ0 = s.keyZ1 = finishZ;
            z += 9f;
        }

        // ---------------------------------------------------------------- pieces

        GameObject Floor(string name, float topY, float z0, float length, Color c)
        {
            if (length <= 0f) return null;
            float h = Mathf.Max(0.5f, topY - (killY + 4f) + 0.5f);
            var go = Look.Box(transform, name, new Vector3(0, topY - h / 2f, z0 + length / 2f), new Vector3(W, h, length), c);
            go.GetComponent<Collider>().sharedMaterial = grip;
            // Kerbs so the edges read clearly.
            for (int k = -1; k <= 1; k += 2)
                Look.Prop(transform, PrimitiveType.Cube, new Vector3(k * (W / 2f - 0.04f), topY + 0.01f, z0 + length / 2f), new Vector3(0.08f, 0.02f, length), Look.White);
            return go;
        }

        void Hazard(float z0, float z1, float edgeY)
        {
            // Warning stripes on both edges of a pit.
            Look.Prop(transform, PrimitiveType.Cube, new Vector3(0, edgeY + 0.006f, z0 - 0.1f), new Vector3(W, 0.012f, 0.2f), Look.Hazard);
            Look.Prop(transform, PrimitiveType.Cube, new Vector3(0, edgeY + 0.006f, z1 + 0.1f), new Vector3(W, 0.012f, 0.2f), Look.Hazard);
        }

        void AddCheckpoint(float cz, float minY, Vector3 spawn, string name = null)
        {
            var cp = new Checkpoint { name = name ?? "Checkpoint " + checkpoints.Count, z = cz, minY = minY, spawn = spawn, reached = checkpoints.Count == 0 };
            if (checkpoints.Count > 0)
            {
                // Checkpoint flag standing ON the deck edge (it used to stand beside the deck and read as a
                // block floating over the sea): a weighted base, a pole, and the flag flying outward, away
                // from the walkway, so nothing hangs over the path.
                float px = W / 2f - 0.16f;
                foreach (float side in new[] { -1f, 1f })
                {
                    float x = side * px;
                    Look.Prop(transform, PrimitiveType.Cylinder, new Vector3(x, spawn.y + 0.04f, cz), new Vector3(0.26f, 0.04f, 0.26f), Look.DummyDark);
                    Look.Prop(transform, PrimitiveType.Cylinder, new Vector3(x, spawn.y + 1.1f, cz), new Vector3(0.07f, 1.1f, 0.07f), Look.White);
                    Look.Prop(transform, PrimitiveType.Sphere, new Vector3(x, spawn.y + 2.22f, cz), Vector3.one * 0.12f, Look.Hazard);
                    var flag = Look.Prop(transform, PrimitiveType.Cube, new Vector3(x + side * 0.33f, spawn.y + 1.9f, cz), new Vector3(0.6f, 0.4f, 0.03f), Look.Hazard);
                    if (side > 0) cp.flag = flag.GetComponent<Renderer>();
                    else cp.flag2 = flag.GetComponent<Renderer>();
                }
            }
            checkpoints.Add(cp);
        }

        // Hint text for the timing controls (default) or the older stick walking (test bot without bot.timing).
        static string H(string timing, string sticks) => Keymap.Timing ? timing : sticks;

        void AddHint(Section s, float from, float to, string text) => hints.Add(new Hint { fromZ = from, toZ = to, text = text });

        void WobblyTile(Vector3 center, Color c)
        {
            var tile = Look.Box(transform, "WobblyTile", center + new Vector3(0, -0.15f, 0), new Vector3(2.0f, 0.3f, 1.9f), c);
            tile.GetComponent<Collider>().sharedMaterial = grip;
            var rb = tile.AddComponent<Rigidbody>();
            rb.mass = 40f;
            rb.angularDamping = 1.5f;
            var hinge = tile.AddComponent<HingeJoint>();
            hinge.anchor = Vector3.zero;
            hinge.axis = Vector3.forward;            // tilts side to side
            hinge.useLimits = true;
            hinge.limits = new JointLimits { min = -28f, max = 28f };
            hinge.useSpring = true;
            hinge.spring = new JointSpring { spring = 900f, damper = 60f, targetPosition = 0f };
        }

        // ---------------------------------------------------------------- runtime

        void Update()
        {
            foreach (var s in sections)
            {
                if (s.kind != SectionKind.Lever) continue;
                if (!s.open && s.lever != null && Mathf.Abs(s.lever.angle) > 35f)
                {
                    s.open = true;
                    s.lever.useSpring = false;   // keep the lever down once it has done its job
                    OnGateOpened?.Invoke();
                }
                if (s.open && s.gate != null && s.gateT < 1f)
                {
                    s.gateT = Mathf.Min(1f, s.gateT + Time.deltaTime / 1.2f);
                    float e = 1f - (1f - s.gateT) * (1f - s.gateT);
                    s.gate.GetComponent<Rigidbody>().MovePosition(s.gateClosed + Vector3.up * 3.2f * e);
                }
            }
        }

        void FixedUpdate()
        {
            foreach (var s in sections)
            {
                if (s.mover == null) continue;
                s.angle = Mathf.Repeat(s.angle + SweeperSpeed * Time.fixedDeltaTime, 360f);
                s.mover.GetComponent<Rigidbody>().MoveRotation(Quaternion.Euler(0f, s.angle, 0f));
            }
        }

        public void MarkReached(Checkpoint cp)
        {
            cp.reached = true;
            if (cp.flag != null) cp.flag.sharedMaterial = Look.Mat(Look.Go);
            if (cp.flag2 != null) cp.flag2.sharedMaterial = Look.Mat(Look.Go);
        }

        public void ResetCourse()
        {
            for (int i = 0; i < checkpoints.Count; i++)
            {
                checkpoints[i].reached = i == 0;
                if (checkpoints[i].flag != null) checkpoints[i].flag.sharedMaterial = Look.Mat(Look.Hazard);
                if (checkpoints[i].flag2 != null) checkpoints[i].flag2.sharedMaterial = Look.Mat(Look.Hazard);
            }
            foreach (var s in sections)
            {
                if (s.kind != SectionKind.Lever) continue;
                s.open = false;
                s.gateT = 0f;
                if (s.gate != null) { s.gate.GetComponent<Rigidbody>().position = s.gateClosed; s.gate.position = s.gateClosed; }
                if (s.lever != null)
                {
                    s.lever.useSpring = true;
                    var rb = s.lever.GetComponent<Rigidbody>();
                    rb.position = s.leverPos; rb.rotation = s.leverRot;   // upright again, or the gate re-opens at GO
                    s.lever.transform.SetPositionAndRotation(s.leverPos, s.leverRot);
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
            }
        }

        public string HintAt(float hz)
        {
            foreach (var h in hints) if (hz >= h.fromZ && hz < h.toZ) return h.text;
            return "";
        }

        /// <summary>The section at this z (the first one before the start, the last one past the end).</summary>
        public Section SectionAt(float sz)
        {
            if (sections.Count == 0) return null;
            for (int i = 0; i < sections.Count; i++) if (sz < sections[i].z1) return sections[i];
            return sections[sections.Count - 1];
        }

        /// <summary>
        /// For a sweeper section: where along the course its arm crosses the line x = atX, or null if
        /// it isn't over that line right now.
        /// </summary>
        public static float? SweeperCrossZ(Section s, float atX)
        {
            if (s.mover == null) return null;
            Vector3 d = s.mover.right, p = s.mover.position;
            if (d.x < 0.05f) return null;
            float along = (atX - p.x) / d.x;
            if (along < 0.2f || along > s.moverLength) return null;
            return p.z + d.z * along;
        }
    }
}
