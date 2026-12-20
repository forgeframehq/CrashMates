using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CrashMates
{
    /// <summary>
    /// Test pilot: adds TWO virtual Xbox-style gamepads and plays the course through the real
    /// input path (join with A, start, sticks, triggers), logging what the dummy does.
    ///
    /// Turn on by creating an empty file "bot.on" in the project folder (next to Assets), or by
    /// starting a build with -bot. Log: Logs/bot-run.txt in the project folder (or next to the build).
    /// It drives whichever pad got the LEFT side as the left half of the body, like two people would.
    /// </summary>
    public class Bot : MonoBehaviour
    {
        public static bool Wanted()
        {
            foreach (var a in System.Environment.GetCommandLineArgs()) if (a == "-bot") return true;
            return Application.isEditor && (File.Exists(Path.Combine(Application.dataPath, "..", "bot.on")) || Solo);
        }

        /// <summary>"bot.solo" next to Assets: the bot joins ONE pad and plays only the left side; the AI buddy plays the right.</summary>
        public static bool Solo => Arg("-solo") || (Application.isEditor && File.Exists(Path.Combine(Application.dataPath, "..", "bot.solo")));

        /// <summary>Timing controls for the bot: "bot.timing" next to Assets, or "-timing" on a build's command line.</summary>
        public static bool TimingWanted => Arg("-timing") || (Application.isEditor && File.Exists(Path.Combine(Application.dataPath, "..", "bot.timing")));

        static bool Arg(string name)
        {
            foreach (var a in System.Environment.GetCommandLineArgs()) if (a == name) return true;
            return false;
        }

        /// <summary>"bot.timing" next to Assets: GameFlow turns timing controls on and the bot plays the bars:
        /// A when its slider is in the gap, X to start a jump (and on its JUMP bar), D-pad for arrow sequences.</summary>
        public static bool TimingOn => Keymap.Timing;

        Gamepad padA, padB;
        GamepadState sa, sb;
        GameFlow flow;
        Dummy dummy;
        Course course;
        StringBuilder log = new StringBuilder();
        string logPath;
        float t, nextSample, phaseT;
        int stepSide;           // 0 = left leg next, 1 = right
        int runs;
        float bestZ;
        float lastProgressT;
        float lastZ;
        int hand;               // monkey bars: which hand reaches next
        float oneHandT;         // wall: time spent hanging on one hand
        bool letGo;             // monkey bars: the rear hand has been told to let go
        float jumpT;            // time since the last jump press
        float lyingT;           // time spent lying on a deck (not hanging)
        float barStillT;        // monkey bars: time hanging without moving forward
        float barBestZ;
        float recoverT;         // time since the last get-up press
        readonly float[] pressedStart = { -9f, -9f };     // timing: bar.start we already pressed for (L, R)
        readonly float[] pressedJump = { -9f, -9f };
        object pressedNote;                                // arrow sequence: last note pressed
        System.Reflection.FieldInfo seqField;
        int steps, arrowsPressed;

        public void Init(GameFlow f, Dummy d, Course c)
        {
            flow = f; dummy = d; course = c;
            padA = InputSystem.AddDevice<Gamepad>("BotPadA");
            padB = InputSystem.AddDevice<Gamepad>("BotPadB");
            string dir = Application.isEditor ? Path.Combine(Application.dataPath, "..", "Logs") : Path.Combine(Application.dataPath, "..");
            Directory.CreateDirectory(dir);
            logPath = Path.Combine(dir, "bot-run.txt");
            Log($"Bot started {System.DateTime.Now:u}. Two virtual gamepads added.{(Solo ? " SOLO: left side only, AI buddy on the right." : "")}{(TimingOn ? " TIMING controls." : "")}");
            var parts = new StringBuilder();
            foreach (var s in course.sections) parts.Append($"{s.kind} {s.z0:F1}-{s.z1:F1}  ");
            Log("Course: " + parts);
        }

        void OnDestroy()
        {
            if (padA != null && padA.added) InputSystem.RemoveDevice(padA);
            if (padB != null && padB.added) InputSystem.RemoveDevice(padB);
            Flush();
        }

        void Log(string s)
        {
            log.AppendLine($"[{Time.time,7:F2}] {s}");
            if (log.Length > 2000) Flush();
        }

        void Flush()
        {
            if (logPath == null || log.Length == 0) return;
            File.AppendAllText(logPath, log.ToString());
            log.Clear();
        }

        void Update()
        {
            t += Time.deltaTime;
            sa = new GamepadState();
            sb = new GamepadState();

            switch (flow.StateName)
            {
                case "Join":
                    // A on pad A, then A on pad B, then A to start.
                    if (t > 1.0f && t < 1.05f) Press(ref sa);
                    if (t > 1.5f && t < 1.55f && !Solo) Press(ref sb);
                    if (t > 2.2f && t < 2.25f) Press(ref sa);
                    break;
                case "Finished":
                    if (flow.StateTime > 2f && flow.StateTime < 2.05f)
                    {
                        Log($"FINISHED run {runs + 1} in {flow.RaceTime:F1}s{(TimingOn ? $" (timing: {steps} step presses, {arrowsPressed} arrows)" : "")}");
                        runs++;
                        bestZ = 0f;             // a new lap starts back at the start
                        lastProgressT = t;
                        Press(ref sa);
                    }
                    break;
                case "Race":
                    Drive();
                    Sample();
                    break;
            }
            InputSystem.QueueStateEvent(padA, sa);
            InputSystem.QueueStateEvent(padB, sb);
        }

        static void Press(ref GamepadState s) => s = s.WithButton(GamepadButton.South);

        // Sets the stick/trigger state of whichever pad drives that side.
        void Side(bool leftSide, Vector2 leg, Vector2 arm, bool grab, bool jump)
        {
            bool aIsLeft = flow.LeftSeatIsFirst;
            bool usePadA = leftSide == aIsLeft;
            if (Solo && !leftSide) return;      // the AI buddy plays this half
            ref GamepadState s = ref (usePadA ? ref sa : ref sb);
            s.leftStick = leg;
            s.rightStick = arm;
            s.rightTrigger = grab ? 1f : 0f;
            if (jump && (!TimingOn || leftSide)) s = s.WithButton(TimingOn ? GamepadButton.West : GamepadButton.South);   // timing: one side starts the jump, the other answers on its JUMP bar
            if (getUpNow) s = s.WithButton(GamepadButton.East);
            if (TimingOn) TimingPress(leftSide ? -1 : +1, ref s);
        }

        // Timing pilot: press A when this side's slider is inside 40% of the gap, X on its JUMP bar,
        // and the D-pad arrow for this side's arrow-sequence notes as they reach the ring.
        void TimingPress(int side, ref GamepadState s)
        {
            var w = TimingWalk.Current;
            if (w == null) return;
            float now = Time.time;
            int k = side < 0 ? 0 : 1;
            var b = w.BarOf(side);
            if (b.jump)
            {
                if (pressedJump[k] != b.start && b.Off(now) < w.gapHalf * 0.4f) { pressedJump[k] = b.start; s = s.WithButton(GamepadButton.West); }
            }
            else if (b.active && b.start >= 0f && pressedStart[k] != b.start && b.Off(now) < w.GapHalfNow * 0.4f)
            {
                pressedStart[k] = b.start;
                s = s.WithButton(GamepadButton.South);
                steps++;
            }

            if (seqField == null) seqField = typeof(GameFlow).GetField("seq", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var seq = seqField?.GetValue(flow) as ArrowSeq;
            if (seq == null || seq.Done) return;
            foreach (var n in seq.notes)
            {
                if (n.result != null) continue;
                if (n.side != 0 && n.side != side) continue;
                if (n.side == 0 && side > 0 && !Solo) continue;    // shared notes: the left pad plays them
                if (now < n.t - 0.03f || ReferenceEquals(n, pressedNote)) return;
                pressedNote = n;
                arrowsPressed++;
                s = s.WithButton(n.dir == 1 ? GamepadButton.DpadUp : n.dir == 2 ? GamepadButton.DpadRight : n.dir == 3 ? GamepadButton.DpadDown : GamepadButton.DpadLeft);
                return;
            }
        }
        bool getUpNow;

        void Drive()
        {
            Vector3 p = dummy.Center;
            phaseT += Time.deltaTime;
            float steer = Mathf.Clamp(-p.x * 0.8f, -0.5f, 0.5f);
            Vector2 fwd = new Vector2(steer, 1f).normalized;

            Vector2 legL = Vector2.zero, legR = Vector2.zero, armL = Vector2.zero, armR = Vector2.zero;
            bool grabL = false, grabR = false, jump = false;
            jumpT += Time.deltaTime;

            // What to do comes from the section we're in (and where we are inside it), so the bot can
            // run any layout. Positions are relative to the section's obstacle (keyZ0/keyZ1) and deck.
            var sec = course.SectionAt(p.z);
            var kind = sec.kind;
            float k0 = sec.keyZ0, k1 = sec.keyZ1, deck = sec.entryY;
            bool atGap = kind == Course.SectionKind.Gap && p.z > k0 - (TimingOn ? 1.7f : 1.1f) && p.z < k0 + 0.2f && p.y > deck + 0.3f;
            bool atWall = kind == Course.SectionKind.Wall && p.z > k0 - 1.4f && p.z < k0 + 0.05f && p.y < deck + 2.0f;   // past the face we are on top
            // The bars hang from the end of their section's run-up and the landing is the start of the next
            // one, so look at the previous section too while we're just past the pit.
            if (kind != Course.SectionKind.MonkeyBars)
            {
                int i = course.sections.IndexOf(sec);
                if (i > 0 && course.sections[i - 1].kind == Course.SectionKind.MonkeyBars && p.z < course.sections[i - 1].keyZ1 + 2.1f)
                { sec = course.sections[i - 1]; kind = sec.kind; k0 = sec.keyZ0; k1 = sec.keyZ1; deck = sec.entryY; }
            }
            bool atBars = kind == Course.SectionKind.MonkeyBars && p.z > k0 - 0.7f && p.z < k1 + 2.1f;
            bool atLever = kind == Course.SectionKind.Lever && p.z > k0 - 1.2f && p.z < k0 + 1.0f && !sec.open;
            bool onBeam = kind == Course.SectionKind.Beam && p.z > k0 - 0.8f && p.z < k1 + 0.3f;

            if (atGap)
            {
                jump = jumpT > 0.4f;
                if (jump) jumpT = 0f;
                legL = legR = Vector2.zero;
            }
            else if (kind == Course.SectionKind.Sweeper && dummy.Supported)
            {
                // Keep walking; when the bar is about to reach us, both jump in the same frame.
                float? cz = Course.SweeperCrossZ(sec, p.x);
                float ahead = cz.HasValue ? cz.Value - p.z : 99f;
                if (ahead > -0.1f && ahead < 0.55f && jumpT > 0.6f) { jump = true; jumpT = 0f; }
                else Walk(fwd, ref legL, ref legR);
            }
            else if (onBeam)
            {
                // Short steps, steering hard back to the middle.
                float s2 = Mathf.Clamp(-p.x * 2f, -0.7f, 0.7f);
                Walk(new Vector2(s2, 0.8f).normalized * 0.75f, ref legL, ref legR);
            }
            else if (atWall)
            {
                // Like a person feeling for the edge: sweep the arm stick between half and full up
                // while holding grab, so the hand passes the top edge of the wall.
                // One hand on the edge isn't enough to lift the body: both players have to get a
                // hand on, then pull together. A hand that's already holding waits (arm still up).
                float sweep = 0.35f + 0.65f * Mathf.PingPong(t * 0.8f, 1f);
                bool heldL = dummy.left.grab != null, heldR = dummy.right.grab != null;
                bool upright = p.y > deck + 0.6f;       // don't grab the floor while lying down
                armL = heldL ? new Vector2(0f, 0.6f) : new Vector2(0f, sweep);
                armR = heldR ? new Vector2(0f, 0.6f) : new Vector2(0f, Mathf.Repeat(sweep + 0.3f, 1f) * 0.65f + 0.35f);
                grabL = upright || heldL;
                grabR = upright || heldR;
                if (p.z > k0 - 0.05f && dummy.chest.position.y > deck + 1.9f && (heldL || heldR))
                {
                    // Chest is over the top: let go and scramble forward onto it.
                    grabL = grabR = false;
                    Walk(fwd, ref legL, ref legR);
                }
                else if (heldL && heldR)
                {
                    armL = armR = new Vector2(0f, -1f);
                    legL = legR = new Vector2(0, 0.6f);
                }
                else if (!heldL && !heldR && p.z < k0 - 0.45f) Walk(fwd, ref legL, ref legR);
                // Hanging on one hand for too long: let go and try again.
                if (heldL != heldR) { oneHandT += Time.deltaTime; if (oneHandT > 4f) { grabL = grabR = false; oneHandT = 0f; } }
                else oneHandT = 0f;
            }
            else if (atBars && !dummy.Supported)
            {
                // Hand over hand, always keeping one hand on: with both on, let go with the rear
                // hand and swing the legs forward; the free hand only closes again once it has
                // moved ahead of the holding hand (so it catches the NEXT bar, not the same one).
                bool hl = dummy.left.grab != null, hr = dummy.right.grab != null;
                float zl = dummy.HandPos(dummy.left).z, zr = dummy.HandPos(dummy.right).z;
                armL = armR = new Vector2(0f, 1f);
                if (hl && hr)
                {
                    grabL = grabR = true;
                    legL = legR = new Vector2(0f, -0.4f);          // settle the swing back
                    if (phaseT > 0.35f) { hand = zl < zr ? 0 : 1; phaseT = 0f; letGo = true; }
                }
                else if (hl || hr)
                {
                    if (letGo) phaseT = 0f;
                    letGo = false;
                    bool freeLeft = !hl;
                    float ahead = freeLeft ? zl - zr : zr - zl;
                    bool close = ahead > 0.3f;
                    if (freeLeft) { grabL = close; grabR = true; } else { grabR = close; grabL = true; }
                    legL = legR = new Vector2(0f, 1f);              // swing forward
                }
                else { grabL = grabR = true; legL = legR = new Vector2(0f, 0.5f); }
                if (letGo) { if (hand == 0) grabL = false; else grabR = false; }
                if (p.z > k1 + 0.05f) { grabL = grabR = false; legL = legR = new Vector2(0f, 1f); }   // over the landing: drop
                // Hanging near the far end without getting any further (the last bar sits short of the
                // landing lip): swing forward hard, then let go with both hands at the front of the swing.
                if (p.z > barBestZ + 0.15f) { barBestZ = p.z; barStillT = 0f; } else barStillT += Time.deltaTime;
                if (barStillT > 4f && p.z > k1 - 1.6f)
                {
                    legL = legR = new Vector2(0f, 1f);
                    if (dummy.chest.GetComponent<Rigidbody>().linearVelocity.z > 0.4f) { grabL = grabR = false; barStillT = 2.5f; }
                }
            }
            else if (atBars)
            {
                // Standing at the start of the bars: arms up, walk to the edge, then stop there
                // until both hands have hold of the first bar (stepping off empty-handed = pit).
                armL = armR = new Vector2(0f, 1f);
                grabL = grabR = true;
                bool both = dummy.left.grab != null && dummy.right.grab != null;
                if (p.z > k1 - 0.1f) { grabL = grabR = false; armL = armR = Vector2.zero; Walk(fwd, ref legL, ref legR); }   // landed
                else if (p.z < k0 - 0.55f && !(dummy.left.grab != null || dummy.right.grab != null)) Walk(fwd, ref legL, ref legR);
                else if (both) legL = legR = new Vector2(0f, 1f);   // swing off the edge
            }
            else if (atLever)
            {
                armL = armR = new Vector2(0f, 0.3f);
                grabL = grabR = true;
                if (dummy.Hanging) armL = armR = new Vector2(0f, -1f);
                Walk(fwd, ref legL, ref legR);
            }
            else Walk(fwd, ref legL, ref legR);
            if (!atBars || dummy.Supported) { barStillT = 0f; barBestZ = p.z; }

            // Lying still for a while (not hanging; "Supported" is false when lying flat on the wall top): press get-up (B).
            float tilt = Vector3.Angle(dummy.chest.transform.up, Vector3.up);
            recoverT += Time.deltaTime;
            if (!dummy.Hanging && tilt > 65f && dummy.chest.GetComponent<Rigidbody>().linearVelocity.magnitude < 0.6f) lyingT += Time.deltaTime; else lyingT = 0f;
            bool getUp = lyingT > 2f && recoverT > 1.5f;
            if (getUp) { recoverT = 0f; Log($"lying at z={p.z:F1} -> get up"); }

            getUpNow = getUp;
            if (TimingOn && !dummy.Hanging)
            {
                // Timing: the stick only steers the next step (read at the press), so keep it pointing ahead.
                Vector2 st = onBeam ? new Vector2(Mathf.Clamp(-p.x * 2f, -0.7f, 0.7f), 0.8f) : fwd;
                legL = legR = st.normalized;
            }
            Side(true, legL, armL, grabL, jump);
            Side(false, legR, armR, grabR, jump);

            if (p.z > bestZ + 0.5f) { bestZ = p.z; lastProgressT = t; }
            if (t - lastProgressT > 25f)
            {
                Log($"STUCK at z={p.z:F1} y={p.y:F1} for 25s -> respawn");
                lastProgressT = t;
                sa = sa.WithButton(GamepadButton.North);
            }
        }

        // Alternate legs: flick one stick for 0.22 s, release for 0.18 s, then the other side.
        void Walk(Vector2 dir, ref Vector2 legL, ref Vector2 legR)
        {
            const float flick = 0.22f, rest = 0.18f;
            if (phaseT > flick + rest) { phaseT = 0f; stepSide = 1 - stepSide; }
            if (phaseT < flick)
            {
                if (stepSide == 0) legL = dir; else legR = dir;
            }
        }

        void Sample()
        {
            if (t < nextSample) return;
            nextSample = t + 1f;
            Vector3 p = dummy.Center;
            float tilt = Vector3.Angle(dummy.chest.transform.up, Vector3.up);
            float speed = (p.z - lastZ);
            lastZ = p.z;
            Log($"z={p.z,6:F2} x={p.x,5:F2} y={p.y,5:F2} tilt={tilt,5:F1} dz/s={speed,5:F2} supported={dummy.Supported} hanging={dummy.Hanging} hold={(dummy.left.grab != null ? "L" : "-")}{(dummy.right.grab != null ? "R" : "-")} chestY={dummy.chest.position.y:F2} handLY={dummy.HandPos(dummy.left).y:F2} armIn={dummy.left.input.arm.y:F2},{dummy.right.input.arm.y:F2} grabIn={dummy.left.input.grab} cp={flow.CheckpointName}");
        }
    }
}
