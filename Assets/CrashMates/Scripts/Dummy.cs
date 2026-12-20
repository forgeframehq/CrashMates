using System.Collections.Generic;
using UnityEngine;

namespace CrashMates
{
    /// <summary>
    /// The floppy crash-test dummy: an active ragdoll made of primitive bodies joined by
    /// ConfigurableJoints. Each side (one arm + one leg) is driven by its own SideInput, so
    /// two people share one body.
    ///
    /// Movement model (kept deliberately simple so it is readable and tunable):
    ///  - The torso is held roughly upright by a balance torque, and the pelvis is held at
    ///    standing height by a support force while a foot is on the ground.
    ///  - A STEP happens when a side swings its leg (stick out) and then plants it (lets go)
    ///    and that foot touches ground. Each step pushes the body the way the leg swung.
    ///    Alternating sides gives full steps; the same side twice is a weak shuffle.
    ///  - Lifting BOTH legs at once removes the support, so the dummy falls over.
    ///  - Hands grab with a ball joint to whatever they touch; pulling the arm down while
    ///    holding on climbs (an assist force lifts the chest toward the hand).
    /// </summary>
    public class Dummy : MonoBehaviour
    {
        public class Side
        {
            public string name;
            public float sign;                   // -1 left, +1 right
            public Rigidbody upperArm, foreArm, thigh, shin, foot;
            public ConfigurableJoint shoulder, elbow, hip, knee, ankle;
            public SideInput input;

            public Joint grab;                    // ball joint at the hand: holds position, wrist turns freely
            public Rigidbody grabbedBody;
            public bool lifted;
            public float liftedAt;
            public Vector3 swingDir = Vector3.forward;
            public float swingMag, swingPeak;
            public bool pending;
            public float releasedAt;
            public Vector3 pendingDir;
            public float pendingMag;
            public bool footDown;
            public float jumpAt = -10f;
        }

        // ---- tuning ----
        public float standHeight = 0.97f;       // pelvis centre above ground when standing
        public float stepSpeed = 1.7f;          // m/s added by a good step
        public float shuffleFactor = 0.45f;     // same leg twice
        public float groundDrag = 2.6f;         // horizontal slow-down while standing
        public float bigJump = 5.6f, smallHop = 2.6f;
        public float climbStrength = 22f;       // one hand can just haul up; two hands climb fast

        [System.NonSerialized] public Side left, right;
        public Rigidbody pelvis, chest, head;
        public readonly List<Rigidbody> parts = new List<Rigidbody>();
        public bool controlsEnabled;
        public Vector3 facing = Vector3.forward;
        public Vector3 inputForward = Vector3.forward, inputRight = Vector3.right;
        public System.Action<Vector3> OnStep;
        public System.Action OnJump;
        /// <summary>A side stepped: (side, in-sync streak). Streak counts good alternating steps.</summary>
        public System.Action<Side, int> OnStepSide;
        /// <summary>Jump result: "PERFECT", "GOOD", "WOBBLY" or "HOP" (with the side that hopped, else null).</summary>
        public System.Action<string, Side> OnJumpResult;

        // ---- feel ----
        /// <summary>Timing controls set this (above 0) to own the step speed: in sync = faster.</summary>
        public float timingBoost = 0f;
        public float syncBoostPerStep = 0.07f;   // extra step speed per in-sync step beyond the 2nd
        public int syncBoostMaxSteps = 4;        // so at most +28%
        int syncStreak;
        float recoverReadyAt;
        public int SyncStreak => syncStreak;

        readonly HashSet<Collider> own = new HashSet<Collider>();
        readonly Dictionary<Rigidbody, Vector3> spawnOffset = new Dictionary<Rigidbody, Vector3>();
        readonly RaycastHit[] hits = new RaycastHit[16];
        readonly Collider[] overlaps = new Collider[16];
        float totalMass;
        float lastStepSide;
        float lastStepAt = -10f;
        float lastJumpAt = -10f;
        float lyingTime, getUpUntil;
        bool supported;
        public bool Supported => supported;
        public bool Hanging => (left.grab != null) || (right.grab != null);
        public Vector3 Center => pelvis != null ? pelvis.position : transform.position;

        // ---------------------------------------------------------------- build

        public static Dummy Create(Vector3 feetPos, Color leftColor, Color rightColor)
        {
            var root = new GameObject("Dummy");
            var d = root.AddComponent<Dummy>();
            d.Build(feetPos, leftColor, rightColor);
            return d;
        }

        void Build(Vector3 feet, Color leftColor, Color rightColor)
        {
            Vector3 p = feet + Vector3.up * 0.02f;
            pelvis = Part("Pelvis", PrimitiveType.Cube, p + new Vector3(0, 0.97f, 0), new Vector3(0.36f, 0.22f, 0.24f), 10f, Look.DummyBody);
            chest = Part("Chest", PrimitiveType.Cube, p + new Vector3(0, 1.30f, 0), new Vector3(0.44f, 0.42f, 0.26f), 12f, Look.DummyBody);
            head = Part("Head", PrimitiveType.Sphere, p + new Vector3(0, 1.68f, 0), Vector3.one * 0.28f, 3f, Look.DummyBody);

            Joint(chest, pelvis, p + new Vector3(0, 1.09f, 0), 2200f, 90f, 30f, 25f, 20f);
            Joint(head, chest, p + new Vector3(0, 1.53f, 0), 350f, 18f, 40f, 40f, 30f);

            left = BuildSide("Left", -1f, p, leftColor);
            right = BuildSide("Right", 1f, p, rightColor);

            // Looks (glossy shells, decals, joints, gloves, boots) live in DummyLook.
            look = DummyLook.Dress(this, p, leftColor, rightColor);
            // Laptop builds: the jointed Human Character Dummy worn over the ragdoll (visual only).
            // (Not with the round blob look: the mannequin is a thin, jointed human.)
            if (!DummyLook.Blob) skin = DummySkin.TryCreate(this, p, leftColor, rightColor);

            foreach (var rb in parts)
            {
                totalMass += rb.mass;
                spawnOffset[rb] = rb.position - feet;
                foreach (var c in rb.GetComponents<Collider>()) own.Add(c);
            }
            // The body never collides with itself (joints keep it together).
            var list = new List<Collider>(own);
            for (int i = 0; i < list.Count; i++)
                for (int j = i + 1; j < list.Count; j++)
                    Physics.IgnoreCollision(list[i], list[j], true);
        }

        Side BuildSide(string name, float s, Vector3 p, Color color)
        {
            var side = new Side { name = name, sign = s };
            float sx = 0.29f * s;
            side.upperArm = Part(name + "UpperArm", PrimitiveType.Capsule, p + new Vector3(sx, 1.33f, 0), new Vector3(0.12f, 0.17f, 0.12f), 2f, color);
            side.foreArm = Part(name + "ForeArm", PrimitiveType.Capsule, p + new Vector3(sx, 0.99f, 0), new Vector3(0.11f, 0.18f, 0.11f), 1.6f, color);
            float hx = 0.11f * s;
            side.thigh = Part(name + "Thigh", PrimitiveType.Capsule, p + new Vector3(hx, 0.65f, 0), new Vector3(0.16f, 0.22f, 0.16f), 5f, color);
            side.shin = Part(name + "Shin", PrimitiveType.Capsule, p + new Vector3(hx, 0.27f, 0), new Vector3(0.13f, 0.18f, 0.13f), 3f, color);
            side.foot = Part(name + "Foot", PrimitiveType.Cube, p + new Vector3(hx, 0.04f, 0.05f), new Vector3(0.12f, 0.07f, 0.26f), 1.2f, Look.DummyDark);

            side.shoulder = Joint(side.upperArm, chest, p + new Vector3(sx, 1.49f, 0), 320f, 22f, 177f, 80f, 120f);
            side.elbow = Joint(side.foreArm, side.upperArm, p + new Vector3(sx, 1.16f, 0), 160f, 12f, 150f, 20f, 20f);
            side.hip = Joint(side.thigh, pelvis, p + new Vector3(hx, 0.87f, 0), 1000f, 45f, 120f, 35f, 50f);
            side.knee = Joint(side.shin, side.thigh, p + new Vector3(hx, 0.45f, 0), 650f, 32f, 150f, 8f, 8f);
            side.ankle = Joint(side.foot, side.shin, p + new Vector3(hx, 0.08f, 0), 220f, 12f, 45f, 15f, 15f);

            var footCol = side.foot.GetComponent<Collider>();
            footCol.sharedMaterial = new PhysicsMaterial("Sole") { dynamicFriction = 1.1f, staticFriction = 1.3f, frictionCombine = PhysicsMaterialCombine.Maximum };
            return side;
        }

        Rigidbody Part(string name, PrimitiveType type, Vector3 pos, Vector3 scale, float mass, Color c)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(transform, true);
            go.transform.position = pos;
            go.transform.localScale = scale;
            Look.Paint(go, c);
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.6f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.solverIterations = 14;
            rb.solverVelocityIterations = 4;
            rb.maxAngularVelocity = 30f;
            parts.Add(rb);
            return rb;
        }

        /// <summary>Joint at a world point. All parts start unrotated, so the joint frame equals the
        /// part's local frame and targets are plain local rotations (see SetTarget).</summary>
        ConfigurableJoint Joint(Rigidbody child, Rigidbody parent, Vector3 worldAnchor, float spring, float damper,
                                float swingX, float limitY, float limitZ)
        {
            var j = child.gameObject.AddComponent<ConfigurableJoint>();
            j.connectedBody = parent;
            j.anchor = child.transform.InverseTransformPoint(worldAnchor);
            j.autoConfigureConnectedAnchor = true;
            j.axis = Vector3.right;
            j.secondaryAxis = Vector3.up;
            j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Locked;
            j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Limited;
            j.lowAngularXLimit = new SoftJointLimit { limit = -swingX };
            j.highAngularXLimit = new SoftJointLimit { limit = swingX };
            j.angularYLimit = new SoftJointLimit { limit = limitY };
            j.angularZLimit = new SoftJointLimit { limit = limitZ };
            j.rotationDriveMode = RotationDriveMode.Slerp;
            j.slerpDrive = new JointDrive { positionSpring = spring, positionDamper = damper, maximumForce = float.MaxValue };
            j.enableCollision = false;
            j.enablePreprocessing = false;
            return j;
        }

        static void SetTarget(ConfigurableJoint j, Quaternion localTarget)
        {
            // Joint frame == local frame and the start rotation is identity.
            j.targetRotation = Quaternion.Inverse(localTarget);
        }

        /// <summary>Flat black disc on a part's surface (visual only). Only used where the surface
        /// normal is the part's local +Z (chest front) or on the uniformly scaled head.</summary>
        void Sticker(Transform on, Vector3 localPos, float size)
        {
            var disc = Look.Prop(on, PrimitiveType.Cylinder, on.position, Vector3.one, Look.DummyDark);
            disc.name = "Sticker";
            disc.transform.SetParent(on, false);
            disc.transform.localPosition = localPos;
            Vector3 normal = new Vector3(localPos.x, 0f, localPos.z).normalized;
            disc.transform.localRotation = Quaternion.FromToRotation(Vector3.up, normal);
            Vector3 ls = on.lossyScale;
            // Cylinder's Y (thickness) points along the parent's Z; its Z points along the parent's -Y.
            disc.transform.localScale = new Vector3(size / ls.x, 0.02f / ls.z, size / ls.y);
        }

        // ---------------------------------------------------------------- control

        public void SetInput(SideInput l, SideInput r)
        {
            if (left == null || right == null) return;   // lost to a script reload during Play
            if (!controlsEnabled) { l = default; r = default; }
            if (l.jump) left.jumpAt = Time.time;
            if (r.jump) right.jumpAt = Time.time;
            left.input = l;
            right.input = r;
            if (controlsEnabled && (l.recover || r.recover)) Recover();
        }

        /// <summary>B: a heave back onto your feet when you're down or toppling (short cooldown).</summary>
        public void Recover()
        {
            float now = Time.time;
            if (now < recoverReadyAt || chest == null) return;
            float tilt = Vector3.Angle(chest.transform.up, Vector3.up);
            if (tilt < 30f) return;
            getUpUntil = now + 1.0f;
            lyingTime = 0f;
            recoverReadyAt = now + 2.0f;
        }

        void FixedUpdate()
        {
            if (pelvis == null || left == null || right == null) return;
            float now = Time.time;

            bool hipHit = RayDown(pelvis.position, 1.6f, out float groundDist);
            left.footDown = FootDown(left);
            right.footDown = FootDown(right);
            bool anyFoot = left.footDown || right.footDown;

            float tilt = Vector3.Angle(chest.transform.up, Vector3.up);
            bool bothLifted = left.lifted && right.lifted;
            supported = hipHit && groundDist < standHeight + 0.25f && (anyFoot || groundDist < standHeight + 0.05f)
                        && !bothLifted && tilt < 55f;

            Leg(left, now);
            Leg(right, now);
            Arm(left);
            Arm(right);

            // Hanging (monkey bars, wall edge): bleed off sideways swing so the body swings along
            // the course instead of pendulum-ing off the side.
            if (Hanging)
            {
                float k = Mathf.Clamp01(3.5f * Time.fixedDeltaTime);
                foreach (var rb in parts)
                {
                    var v = rb.linearVelocity;
                    v.x -= v.x * k;
                    rb.linearVelocity = v;
                }
            }

            // --- support: hold the pelvis at standing height
            if (supported)
            {
                float err = standHeight - groundDist;
                float vy = pelvis.linearVelocity.y;
                float acc = Mathf.Clamp(9.81f + err * 70f - vy * 10f, 0f, 9.81f * 2.4f);
                pelvis.AddForce(Vector3.up * acc * totalMass * 0.6f, ForceMode.Force);
                chest.AddForce(Vector3.up * acc * totalMass * 0.4f, ForceMode.Force);
                foreach (var rb in parts)
                {
                    var v = rb.linearVelocity; v.y = 0f;
                    rb.AddForce(-v * groundDrag, ForceMode.Acceleration);
                }
            }

            // --- leaning on a held leg: a gentle drift, enough to topple if you hold it too long
            foreach (var s in Sides())
                if (s.lifted && controlsEnabled)
                    chest.AddForce(s.swingDir * s.swingMag * 2.2f, ForceMode.Acceleration);

            // --- swinging while hanging (monkey bars)
            if (Hanging && !supported)
                foreach (var s in Sides())
                    if (s.input.leg.sqrMagnitude > 0.04f)
                        pelvis.AddForce(StickToWorld(s.input.leg) * 7f * totalMass * 0.5f, ForceMode.Force);

            // --- balance
            float bal = supported ? 1f : (Hanging ? 0.2f : 0.5f);
            if (Time.time < floppyUntil) bal *= 0.08f;   // a big miss: go limp for a moment
            Upright(chest, 75f, 13f, bal);
            Upright(pelvis, 55f, 10f, bal);

            // --- get back up after lying on the floor for a moment
            if (tilt > 60f && hipHit && groundDist < 0.7f && pelvis.linearVelocity.magnitude < 1.5f) lyingTime += Time.fixedDeltaTime;
            else lyingTime = 0f;
            if (lyingTime > 1.1f) { getUpUntil = now + 0.9f; lyingTime = 0f; }
            if (now < getUpUntil && tilt > 25f)
            {
                chest.AddForce(Vector3.up * 26f, ForceMode.Acceleration);
                head.AddForce(Vector3.up * 14f, ForceMode.Acceleration);
                pelvis.AddForce(Vector3.up * 8f, ForceMode.Acceleration);
            }

            Jump(now);
        }

        IEnumerable<Side> Sides() { yield return left; yield return right; }

        Vector3 StickToWorld(Vector2 st)
        {
            var v = inputForward * st.y + inputRight * st.x;
            v.y = 0f;
            return v;
        }

        void Leg(Side s, float now)
        {
            Vector2 st = s.input.leg;
            float mag = Mathf.Min(1f, st.magnitude);
            if (mag > 0.35f)
            {
                if (!s.lifted) { s.lifted = true; s.liftedAt = now; s.swingPeak = 0f; }
                s.swingDir = StickToWorld(st).normalized;
                s.swingMag = mag;
                s.swingPeak = Mathf.Max(s.swingPeak, mag);
            }
            else if (mag < 0.2f && s.lifted)
            {
                s.lifted = false;
                s.swingMag = 0f;
                if (now - s.liftedAt > 0.06f)
                {
                    s.pending = true;
                    s.releasedAt = now;
                    s.pendingDir = s.swingDir;
                    s.pendingMag = s.swingPeak;
                }
            }

            if (s.pending)
            {
                if (s.footDown && now - s.releasedAt > 0.04f) { Step(s, now); s.pending = false; }
                else if (now - s.releasedAt > 0.7f) s.pending = false;
            }

            // Pose the leg.
            Vector3 local = Quaternion.Inverse(pelvis.rotation) * (s.lifted ? s.swingDir : facing);
            local.y = 0f;
            if (local.sqrMagnitude < 1e-4f) local = Vector3.forward;
            local.Normalize();
            float swing = s.lifted ? Mathf.Lerp(30f, 72f, s.swingMag) : (s.pending ? 12f : 0f);
            float knee = s.lifted ? Mathf.Lerp(35f, 75f, s.swingMag) : 4f;
            float rad = swing * Mathf.Deg2Rad;
            Vector3 aim = Vector3.down * Mathf.Cos(rad) + local * Mathf.Sin(rad);
            SetTarget(s.hip, Quaternion.FromToRotation(Vector3.down, aim));
            SetTarget(s.knee, Quaternion.AngleAxis(knee, Vector3.right));
            SetTarget(s.ankle, Quaternion.AngleAxis(Mathf.Clamp(swing * local.z - knee, -45f, 45f), Vector3.right));
        }

        void Step(Side s, float now)
        {
            bool alternate = lastStepSide != s.sign || now - lastStepAt > 1.2f;
            bool sameLeg = !alternate;
            // In-sync rhythm: LEFT! RIGHT! LEFT! RIGHT! at a steady pace builds a streak that adds speed.
            float gap = now - lastStepAt;
            if (sameLeg) syncStreak = 0;
            else if (lastStepSide != s.sign && gap > 0.18f && gap < 0.9f) syncStreak++;
            else syncStreak = 1;
            float boost = 1f + syncBoostPerStep * Mathf.Clamp(syncStreak - 2, 0, syncBoostMaxSteps);
            if (timingBoost > 0f) boost = timingBoost;
            float speed = stepSpeed * Mathf.Lerp(0.55f, 1f, s.pendingMag) * (alternate ? 1f : shuffleFactor) * boost;
            // Same leg twice: a little stagger toward that side.
            if (sameLeg) chest.AddTorque(facing * (-s.sign) * 1.6f, ForceMode.VelocityChange);
            Vector3 push = s.pendingDir * speed + Vector3.up * 0.5f;
            foreach (var rb in parts) rb.AddForce(push, ForceMode.VelocityChange);
            facing = Vector3.Slerp(facing, s.pendingDir, 0.5f);
            facing.y = 0f;
            facing = facing.sqrMagnitude > 1e-4f ? facing.normalized : Vector3.forward;
            lastStepSide = s.sign;
            lastStepAt = now;
            OnStep?.Invoke(s.foot.position);
            OnStepSide?.Invoke(s, syncStreak);
        }

        void Arm(Side s)
        {
            Vector2 a = s.input.arm;
            float m = Mathf.Min(1f, a.magnitude);
            bool pulling = s.grab != null && a.y < -0.3f;

            Vector3 reach = new Vector3(a.x, a.y * 1.4f, 0.75f).normalized;
            Vector3 dir = pulling ? new Vector3(0f, -0.35f, 1f).normalized : Vector3.Slerp(Vector3.down, reach, Mathf.Clamp01(m * 1.4f));
            SetTarget(s.shoulder, Quaternion.FromToRotation(Vector3.down, dir));
            float bend = pulling ? 110f : Mathf.Lerp(55f, 4f, m);
            SetTarget(s.elbow, Quaternion.AngleAxis(-bend, Vector3.right));

            // Grab / release.
            if (s.grab == null && s.grabbedBody != null) s.grabbedBody = null; // joint broke
            if (s.input.grab)
            {
                if (s.grab == null) TryGrab(s);
            }
            else if (s.grab != null) Release(s);

            // Climb / pull.
            if (pulling)
            {
                float pull = Mathf.Clamp01((-a.y - 0.3f) / 0.7f);
                Vector3 hand = HandPos(s);
                bool overEdge = chest.position.y > hand.y + 0.15f;
                // Pull straight up while below the edge (pushing into the wall just pins you there), then over.
                Vector3 target = hand + Vector3.up * 0.35f + (overEdge ? facing * 0.3f : Vector3.zero);
                Vector3 to = target - chest.position;
                Vector3 accel = to.normalized * Mathf.Min(1f, to.magnitude * 2f) * climbStrength + Vector3.up * 9.81f * 0.55f;
                chest.AddForce(accel * pull * totalMass * 0.5f, ForceMode.Force);
                if (overEdge)
                    chest.AddForce(facing * 14f * totalMass * 0.5f, ForceMode.Force); // mantle over the edge
                else if (chest.position.y < hand.y + 0.4f)
                {
                    // Heave: steer the whole body's climb speed (each pulling hand adds half), so a
                    // ragdoll pinned against a wall by its own joints and friction still goes up.
                    float want = 1.4f * pull;
                    foreach (var rb in parts)
                        rb.AddForce(Vector3.up * Mathf.Max(0f, want - rb.linearVelocity.y) * 6f, ForceMode.Acceleration);
                }
                if (s.grabbedBody != null && !s.grabbedBody.isKinematic)
                    s.grabbedBody.AddForce((chest.position - hand).normalized * 260f * pull, ForceMode.Force);
            }
        }

        public Vector3 HandPos(Side s) => s.foreArm.transform.TransformPoint(new Vector3(0f, -1.0f, 0f));

        void TryGrab(Side s)
        {
            Vector3 hp = HandPos(s);
            int n = Physics.OverlapSphereNonAlloc(hp, 0.2f, overlaps, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = overlaps[i];
                if (c == null || own.Contains(c)) continue;
                var body = c.attachedRigidbody;
                if (body != null && body.GetComponentInParent<Dummy>() == this) continue;
                // Fixed scenery is held by its top edge only (wall tops, bars): a hand stuck to the
                // middle of a wall face can't be climbed past, it just pins you there.
                if (body == null && c.bounds.size.y > 0.4f && hp.y < c.bounds.max.y - 0.18f) continue;
                // A ball joint, not a FixedJoint: a fixed grip also freezes the forearm's rotation, and with both
                // hands locked like that the ragdoll can't move at all, so it could never climb.
                var j = s.foreArm.gameObject.AddComponent<ConfigurableJoint>();
                j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Locked;
                j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Free;
                j.anchor = new Vector3(0f, -1.0f, 0f);
                j.autoConfigureConnectedAnchor = true;
                j.connectedBody = body;      // null = hold on to the world
                j.breakForce = 9000f;
                j.breakTorque = 9000f;
                j.enableCollision = false;
                s.grab = j;
                s.grabbedBody = body;
                return;
            }
        }

        void Release(Side s)
        {
            if (s.grab != null) Destroy(s.grab);
            s.grab = null;
            s.grabbedBody = null;
        }

        /// <summary>
        /// Jumping rewards pressing A together: within 0.15 s = a clean big jump, then it tilts
        /// more the later the second press (up to 0.5 s). One player alone = a one-legged hop
        /// that tips toward that side (faceplant material).
        /// </summary>
        void Jump(float now)
        {
            float a = left.jumpAt, b = right.jumpAt;
            if (a > 0f && b > 0f)
            {
                float diff = Mathf.Abs(a - b);
                Side late = a > b ? left : right;
                if (supported && now - lastJumpAt > 0.5f)
                {
                    if (diff < 0.15f) { DoJump(bigJump, 1.4f, now); OnJumpResult?.Invoke("PERFECT", null); }
                    else if (diff < 0.3f) { DoJump(bigJump * 0.92f, 1.2f, now); Tip(late, 1.2f, 0f); OnJumpResult?.Invoke("GOOD", null); }
                    else { DoJump(bigJump * 0.78f, 1.0f, now); Tip(late, 2.6f, 0.6f); OnJumpResult?.Invoke("WOBBLY", null); }
                }
                left.jumpAt = right.jumpAt = -10f;
                return;
            }
            foreach (var s in Sides())
            {
                if (s.jumpAt > 0f && now - s.jumpAt > 0.5f)
                {
                    if (supported && now - lastJumpAt > 0.5f)
                    {
                        DoJump(smallHop, 0.4f, now);
                        Tip(s, 1.8f, 1.4f);
                        OnJumpResult?.Invoke("HOP", s);
                    }
                    s.jumpAt = -10f;
                }
            }
        }

        float floppyUntil;

        /// <summary>A badly missed beat: a big, silly crash. The body goes limp for a moment and
        /// gets flung toward that side (Sudhi: "when it fails, it does crazy stupid crashes").</summary>
        public void Crash(Side toward, float seconds)
        {
            floppyUntil = Time.time + seconds;
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            Tip(toward, 3.2f, Random.Range(-1.2f, 1.6f));
            Push(right * toward.sign * 1.2f + Vector3.up * 1.6f);
            head.AddForce(Random.insideUnitSphere * 2.5f, ForceMode.VelocityChange);
        }

        /// <summary>True while the body is lying down (chest tipped well over) and not hanging.</summary>
        public bool Fallen => chest != null && !Hanging && Vector3.Dot(chest.transform.up, Vector3.up) < 0.4f;

        /// <summary>Timed heave on the wall / swing on the bars: nudge the whole body.</summary>
        public void Push(Vector3 dv) { foreach (var rb in parts) rb.AddForce(dv, ForceMode.VelocityChange); }

        /// <summary>A badly timed step: the body lurches toward that side.</summary>
        public void Wobble(Side toward, float roll, float pitch) => Tip(toward, roll, pitch);

        /// <summary>Spin the torso toward a side (roll) and forward (pitch), in rad/s.</summary>
        void Tip(Side toward, float roll, float pitch)
        {
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            chest.AddTorque(facing * (-toward.sign) * roll + right * pitch, ForceMode.VelocityChange);
        }

        void DoJump(float up, float forward, float now)
        {
            Vector3 v = Vector3.up * up + facing * forward;
            foreach (var rb in parts) rb.AddForce(v, ForceMode.VelocityChange);
            lastJumpAt = now;
            OnJump?.Invoke();
        }

        void Upright(Rigidbody rb, float k, float d, float strength)
        {
            Quaternion target = Quaternion.LookRotation(facing, Vector3.up);
            Quaternion delta = target * Quaternion.Inverse(rb.rotation);
            delta.ToAngleAxis(out float angle, out Vector3 axis);
            if (float.IsNaN(axis.x) || axis.sqrMagnitude < 1e-6f) return;
            if (angle > 180f) angle -= 360f;
            Vector3 torque = axis.normalized * (angle * Mathf.Deg2Rad * k) - rb.angularVelocity * d;
            rb.AddTorque(torque * strength, ForceMode.Acceleration);
        }

        bool RayDown(Vector3 from, float dist, out float hitDist)
        {
            int n = Physics.RaycastNonAlloc(from, Vector3.down, hits, dist, ~0, QueryTriggerInteraction.Ignore);
            hitDist = float.MaxValue;
            for (int i = 0; i < n; i++)
                if (!own.Contains(hits[i].collider) && hits[i].distance < hitDist) hitDist = hits[i].distance;
            return hitDist < float.MaxValue;
        }

        bool FootDown(Side s)
        {
            Vector3 from = s.foot.position + Vector3.up * 0.03f;
            return RayDown(from, 0.13f, out _);
        }

        // ---------------------------------------------------------------- respawn

        public void Respawn(Vector3 feet, Vector3 forward)
        {
            Release(left);
            Release(right);
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            facing = forward.normalized;
            Quaternion rot = Quaternion.LookRotation(facing, Vector3.up);
            foreach (var rb in parts)
            {
                Vector3 pos = feet + rot * spawnOffset[rb];
                rb.position = pos;
                rb.rotation = rot;
                rb.transform.SetPositionAndRotation(pos, rot);
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            foreach (var s in Sides())
            {
                s.lifted = s.pending = false;
                s.jumpAt = -10f;
            }
            lyingTime = 0f;
            getUpUntil = 0f;
        }

        DummyLook look;
        DummySkin skin;

        /// <summary>Swap the character skin (lobby). False if that character's pack isn't in this build.</summary>
        public bool SetCharacter(int c)
        {
            if (DummyLook.Blob || !DummySkin.Available(c)) return false;
            if (skin != null) Destroy(skin.gameObject);
            skin = null;
            foreach (var r in GetComponentsInChildren<Renderer>(true)) if (r.name == "Look") r.enabled = true;
            Vector3 feet = pelvis.position + Vector3.down * 0.97f;
            var oldRot = transform.rotation;
            skin = DummySkin.TryCreate(this, feet, Look.PlayerOne, Look.PlayerTwo, c);
            if (skin == null) return false;
            DummySkin.Character = c;
            return true;
        }

        public void SetBody(Color c) { if (look != null) look.SetBody(c); if (skin != null) skin.SetBody(c); }

        public void SetColors(Color leftColor, Color rightColor)
        {
            if (look != null) look.SetColors(leftColor, rightColor);
            if (skin != null) skin.SetColors(leftColor, rightColor);
            foreach (var rb in new[] { left.upperArm, left.foreArm, left.thigh, left.shin }) Look.Paint(rb.gameObject, leftColor);
            foreach (var rb in new[] { right.upperArm, right.foreArm, right.thigh, right.shin }) Look.Paint(rb.gameObject, rightColor);
        }
    }
}
