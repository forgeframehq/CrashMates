using System.Collections.Generic;
using UnityEngine;

namespace CrashMates
{
    /// <summary>
    /// The first test course, built from boxes in code (about one minute when it goes well).
    /// Runs along +Z: steps → jump gap → climb wall → monkey bars → lever gate → wobbly tiles → finish.
    /// </summary>
    public class Course : MonoBehaviour
    {
        public class Checkpoint
        {
            public string name;
            public float z;              // passed when the pelvis crosses this z...
            public float minY;           // ...while above this height
            public Vector3 spawn;
            public Renderer flag;
            public bool reached;
        }

        public class Hint
        {
            public float fromZ, toZ;
            public string text;
        }

        public readonly List<Checkpoint> checkpoints = new List<Checkpoint>();
        public readonly List<Hint> hints = new List<Hint>();
        public float finishZ;
        public float finishMinY;
        public float killY = -4f;
        public Vector3 StartSpawn => checkpoints[0].spawn;

        HingeJoint lever;
        Transform gate;
        Vector3 gateClosed;
        bool gateOpen;
        float gateT;
        public bool GateOpen => gateOpen;
        public System.Action OnGateOpened;

        const float W = 3.2f;   // course width

        public static Course Build()
        {
            var go = new GameObject("Course");
            var c = go.AddComponent<Course>();
            c.Make();
            return c;
        }

        void Make()
        {
            var t = transform;
            var grip = new PhysicsMaterial("Floor") { dynamicFriction = 0.8f, staticFriction = 0.9f };

            // 1. Start pad.
            Floor(t, "Start", 0f, 0f, 10f, grip, Look.Ground);
            AddCheckpoint("Start", -1f, -1f, new Vector3(0, 0f, 2f));
            Look.Box(t, "StartLine", new Vector3(0, 0.005f, 3.2f), new Vector3(W, 0.01f, 0.15f), Look.White);
            AddHint(-5f, 9.5f, "Flick your stick to swing your leg, let go to plant it. Take turns: left, right, left...");

            // 2. Three small steps up to 0.6 m.
            for (int i = 0; i < 3; i++)
                Floor(t, "Step" + (i + 1), 0.2f * (i + 1), 10f + 1.5f * i, 1.5f, grip, i % 2 == 0 ? Look.GroundAlt : Look.Ground);
            Floor(t, "PreGap", 0.6f, 14.5f, 3.5f, grip, Look.Ground);
            AddHint(9.5f, 14.5f, "Steps: lift your knee a little higher.");

            // 3. Jump gap (1.2 m).
            Hazard(t, 18f, 19.2f, 0.6f);
            Floor(t, "PostGap", 0.6f, 19.2f, 6.8f, grip, Look.GroundAlt);
            AddCheckpoint("Checkpoint 1", 20.5f, 0.2f, new Vector3(0, 0.6f, 21f));
            AddHint(15.5f, 19.5f, "Gap! Both press JUMP at the same moment for a big jump.");

            // 4. Climbing wall: 1.6 m from 0.6 to 2.2.
            Look.Box(t, "Wall", new Vector3(0, 1.4f, 26.25f), new Vector3(W, 1.6f, 0.5f), Look.Wood).GetComponent<Collider>().sharedMaterial = grip;
            Floor(t, "Upper", 2.2f, 26f, 8f, grip, Look.Ground);
            AddCheckpoint("Checkpoint 2", 28f, 1.8f, new Vector3(0, 2.2f, 28.5f));
            AddHint(22.5f, 27.5f, "Wall: reach up, hold GRAB on the top edge, then pull your arm stick DOWN to climb.");

            // 5. Monkey bars over a pit.
            float barY = 2.2f + 2.0f;     // reachable from standing with an arm straight up
            for (int i = 0; i < 7; i++)
            {
                var bar = Look.Box(t, "Bar" + (i + 1), new Vector3(0, barY, 33.9f + 0.6f * i), new Vector3(W - 0.4f, 0.09f, 0.09f), Look.Metal);
                bar.GetComponent<Collider>().sharedMaterial = grip;
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Look.Box(t, "BarRail", new Vector3(s * (W / 2f - 0.1f), barY + 0.05f, 35.93f), new Vector3(0.12f, 0.12f, 4.2f), Look.Hazard);
                Look.Box(t, "BarPostA", new Vector3(s * (W / 2f - 0.1f), (barY + 2.2f) / 2f, 33.85f), new Vector3(0.14f, barY - 2.2f, 0.14f), Look.Hazard);
                Look.Box(t, "BarPostB", new Vector3(s * (W / 2f - 0.1f), (barY + 2.2f) / 2f, 38.0f), new Vector3(0.14f, barY - 2.2f, 0.14f), Look.Hazard);
            }
            Hazard(t, 34f, 37.7f, 2.2f);
            Floor(t, "Landing", 2.2f, 37.7f, 8.3f, grip, Look.GroundAlt);
            AddCheckpoint("Checkpoint 3", 40.5f, 1.8f, new Vector3(0, 2.2f, 41f));
            AddHint(32f, 38.3f, "Monkey bars: grab a bar, swing with your leg stick, grab the next one. One hand each!");

            // 6. Lever opens the gate.
            BuildLever(t, new Vector3(0, 2.2f, 43.2f));
            gate = Look.Box(t, "Gate", new Vector3(0, 2.2f + 1.5f, 45f), new Vector3(W, 3f, 0.3f), Look.Hazard).transform;
            gateClosed = gate.position;
            var gateRb = gate.gameObject.AddComponent<Rigidbody>();
            gateRb.isKinematic = true;
            for (int s = -1; s <= 1; s += 2)
                Look.Box(t, "GatePost", new Vector3(s * (W / 2f + 0.15f), 2.2f + 2f, 45f), new Vector3(0.3f, 4f, 0.5f), Look.Metal);
            AddHint(41.5f, 45.5f, "Gate's shut. Grab the lever and pull it (arm stick down) or shove it over.");

            // 7. Wobbly tiles over a pit.
            Floor(t, "PreTiles", 2.2f, 46f, 0f, grip, Look.Ground);
            for (int i = 0; i < 5; i++) WobblyTile(t, new Vector3(0, 2.2f, 47f + 2f * i), grip, i % 2 == 0 ? Look.Wood : Look.GroundAlt);
            Hazard(t, 46f, 56f, 2.2f);
            AddHint(45.5f, 56f, "Wobbly! Small steps, stay in the middle.");

            // 8. Finish.
            Floor(t, "Finish", 2.2f, 56f, 9f, grip, Look.Ground);
            finishZ = 61f;
            finishMinY = 1.8f;
            for (int i = 0; i < 8; i++)
                Look.Box(t, "FinishLine", new Vector3(-W / 2f + W / 16f + i * W / 8f, 2.205f, finishZ), new Vector3(W / 8f, 0.01f, 0.4f), i % 2 == 0 ? Look.White : Look.DummyDark);
            for (int s = -1; s <= 1; s += 2)
                Look.Box(t, "ArchPost", new Vector3(s * (W / 2f + 0.2f), 2.2f + 1.7f, finishZ), new Vector3(0.25f, 3.4f, 0.25f), Look.White);
            for (int i = 0; i < 10; i++)
                Look.Box(t, "ArchTop", new Vector3(-W / 2f - 0.2f + i * (W + 0.4f) / 9f, 2.2f + 3.5f, finishZ), new Vector3((W + 0.4f) / 10f + 0.02f, 0.35f, 0.3f), i % 2 == 0 ? Look.DummyDark : Look.White);
            AddHint(56f, 70f, "Almost there!");

            // Scenery: a distant floor so pits don't look like the void.
            Look.Box(t, "DeepFloor", new Vector3(0, -9f, 30f), new Vector3(60f, 1f, 120f), new Color(0.30f, 0.40f, 0.50f));
        }

        // ---------------------------------------------------------------- pieces

        GameObject Floor(Transform t, string name, float topY, float z0, float length, PhysicsMaterial mat, Color c)
        {
            if (length <= 0f) return null;
            float h = Mathf.Max(0.5f, topY + 0.5f);
            var go = Look.Box(t, name, new Vector3(0, topY - h / 2f, z0 + length / 2f), new Vector3(W, h, length), c);
            go.GetComponent<Collider>().sharedMaterial = mat;
            // Kerbs so the edges read clearly.
            for (int s = -1; s <= 1; s += 2)
                Look.Prop(t, PrimitiveType.Cube, new Vector3(s * (W / 2f - 0.04f), topY + 0.01f, z0 + length / 2f), new Vector3(0.08f, 0.02f, length), Look.White);
            return go;
        }

        void Hazard(Transform t, float z0, float z1, float edgeY)
        {
            // Red-and-white warning stripes on both edges of a pit.
            Look.Prop(t, PrimitiveType.Cube, new Vector3(0, edgeY + 0.006f, z0 - 0.1f), new Vector3(W, 0.012f, 0.2f), Look.Hazard);
            Look.Prop(t, PrimitiveType.Cube, new Vector3(0, edgeY + 0.006f, z1 + 0.1f), new Vector3(W, 0.012f, 0.2f), Look.Hazard);
        }

        void AddCheckpoint(string name, float z, float minY, Vector3 spawn)
        {
            var cp = new Checkpoint { name = name, z = z, minY = minY, spawn = spawn, reached = checkpoints.Count == 0 };
            if (checkpoints.Count > 0)
            {
                Look.Prop(transform, PrimitiveType.Cylinder, new Vector3(W / 2f + 0.3f, spawn.y + 1f, z), new Vector3(0.06f, 1f, 0.06f), Look.White);
                var flag = Look.Prop(transform, PrimitiveType.Cube, new Vector3(W / 2f + 0.3f - 0.3f, spawn.y + 1.75f, z), new Vector3(0.6f, 0.4f, 0.03f), Look.Hazard);
                cp.flag = flag.GetComponent<Renderer>();
            }
            checkpoints.Add(cp);
        }

        void AddHint(float from, float to, string text) => hints.Add(new Hint { fromZ = from, toZ = to, text = text });

        void BuildLever(Transform t, Vector3 basePos)
        {
            var leverBase = Look.Box(t, "LeverBase", basePos + new Vector3(0, 0.15f, 0), new Vector3(0.7f, 0.3f, 0.5f), Look.Metal);
            var handle = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            handle.name = "Lever";
            handle.transform.SetParent(t, false);
            handle.transform.position = basePos + new Vector3(0, 0.3f + 0.6f, 0);
            handle.transform.localScale = new Vector3(0.12f, 0.6f, 0.12f);
            Look.Paint(handle, Look.Go);
            var knob = Look.Prop(handle.transform, PrimitiveType.Sphere, handle.transform.position + Vector3.up * 0.6f, Vector3.one * 0.22f, Look.Go);
            knob.transform.SetParent(handle.transform, true);
            Physics.IgnoreCollision(handle.GetComponent<Collider>(), leverBase.GetComponent<Collider>(), true);
            var rb = handle.AddComponent<Rigidbody>();
            rb.mass = 6f;
            rb.angularDamping = 2f;
            lever = handle.AddComponent<HingeJoint>();
            lever.anchor = new Vector3(0, -1f, 0);   // pivot at the bottom of the handle
            lever.axis = Vector3.right;              // tips forward / back along the course
            lever.useLimits = true;
            lever.limits = new JointLimits { min = -70f, max = 70f };
            lever.useSpring = true;
            lever.spring = new JointSpring { spring = 40f, damper = 4f, targetPosition = 0f };
        }

        void WobblyTile(Transform t, Vector3 center, PhysicsMaterial mat, Color c)
        {
            var tile = Look.Box(t, "WobblyTile", center + new Vector3(0, -0.15f, 0), new Vector3(2.0f, 0.3f, 1.9f), c);
            tile.GetComponent<Collider>().sharedMaterial = mat;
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
            if (!gateOpen && lever != null && Mathf.Abs(lever.angle) > 35f)
            {
                gateOpen = true;
                // Keep the lever down once it has done its job.
                lever.useSpring = false;
                OnGateOpened?.Invoke();
            }
            if (gateOpen && gate != null && gateT < 1f)
            {
                gateT = Mathf.Min(1f, gateT + Time.deltaTime / 1.2f);
                float e = 1f - (1f - gateT) * (1f - gateT);
                gate.GetComponent<Rigidbody>().MovePosition(gateClosed + Vector3.up * 3.2f * e);
            }
        }

        public void MarkReached(Checkpoint cp)
        {
            cp.reached = true;
            if (cp.flag != null) cp.flag.sharedMaterial = Look.Mat(Look.Go);
        }

        public void ResetCourse()
        {
            for (int i = 0; i < checkpoints.Count; i++)
            {
                checkpoints[i].reached = i == 0;
                if (checkpoints[i].flag != null) checkpoints[i].flag.sharedMaterial = Look.Mat(Look.Hazard);
            }
            gateOpen = false;
            gateT = 0f;
            if (gate != null) { gate.GetComponent<Rigidbody>().position = gateClosed; gate.position = gateClosed; }
            if (lever != null)
            {
                lever.useSpring = true;
                var rb = lever.GetComponent<Rigidbody>();
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        public string HintAt(float z)
        {
            foreach (var h in hints) if (z >= h.fromZ && z < h.toZ) return h.text;
            return "";
        }
    }
}
